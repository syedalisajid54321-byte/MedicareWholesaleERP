using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using System.Net.Mail;
using System.Text;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Result of a company management operation. UI layers can display Message without needing
    /// to interpret raw database exceptions.
    /// </summary>
    public sealed class CompanyOperationResult
    {
        private CompanyOperationResult(bool success, string message, Company? company)
        {
            Success = success;
            Message = message;
            Company = company;
        }

        public bool Success { get; }
        public string Message { get; }
        public Company? Company { get; }

        public static CompanyOperationResult Ok(string message, Company? company = null)
            => new(true, message, company);

        public static CompanyOperationResult Fail(string message)
            => new(false, message, null);
    }

    public class CompanyService
    {
        private const string ViewCompaniesPermission = "companies.view";
        private const string CreateCompanyPermission = "companies.create";
        private const string EditCompanyPermission = "companies.edit";
        private const string DeactivateCompanyPermission = "companies.deactivate";

        private const int CompanyNameMaxLength = 200;
        private const int OwnerNameMaxLength = 150;
        private const int PhoneMaxLength = 30;
        private const int EmailMaxLength = 150;
        private const int AddressMaxLength = 300;
        private const int LicenseNumberMaxLength = 100;
        private const int CurrencyMaxLength = 3;

        private const string DuplicateMessage =
            "A company with this name already exists for the selected wholesaler profile.";
        private const string ConcurrencyMessage =
            "This company was changed by another user. Reload the company and try again.";
        private const string DatabaseSaveMessage =
            "The company could not be saved because of a database error.";
        private const string DeadlockMessage =
            "The company could not be deactivated because of a database concurrency conflict. Please try again.";
        private const string LockTimeoutMessage =
            "The company could not be deactivated because the database was busy and the operation timed out. Please try again.";
        private const string MissingRowVersionMessage =
            "This company record is missing its concurrency token. Reload the company and try again.";
        private const string CompanyAccessDeniedMessage =
            "You do not have access to this company.";

        private const int SqlDeadlockErrorNumber = 1205;
        private const int SqlLockTimeoutErrorNumber = 1222;

        private static readonly HashSet<string> SupportedCurrencies = new(StringComparer.OrdinalIgnoreCase)
        {
            "AFN",
            "USD"
        };

        private readonly PermissionService _permissionService;

        private int? CurrentUserId => _permissionService.Context.CurrentUser?.UserId;

        private bool IsGlobalAdmin => _permissionService.Context.CurrentUser?.IsGlobalAdmin == true;

        /// <summary>
        /// Preserves existing call sites (e.g., CompanyWindow) while using the application's
        /// registered permission service and authenticated user context.
        /// </summary>
        public CompanyService()
            : this(AppServices.PermissionService)
        {
        }

        public CompanyService(PermissionService permissionService)
        {
            _permissionService = permissionService ?? throw new ArgumentNullException(nameof(permissionService));
        }

        /// <summary>
        /// Existing Phase 1/3A call site compatibility wrapper.
        /// </summary>
        public async Task<List<Company>> GetAllCompaniesAsync()
            => await GetAllAsync();

        /// <summary>
        /// Returns all companies, including inactive ones, for management screens.
        /// </summary>
        public async Task<List<Company>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewCompaniesPermission);

            using var db = new AppDbContext();

            IQueryable<Company> query = db.Companies.AsNoTracking();

            if (!IsGlobalAdmin)
            {
                int userId = RequireCurrentUserId();
                query = query.Where(c => db.UserCompanyAccess.Any(
                    a => a.UserId == userId && a.CompanyId == c.Id && a.CanView));
            }

            return await query
                .OrderBy(c => c.CompanyName)
                .ToListAsync(cancellationToken);
        }

        /// <summary>
        /// Returns a single company by Id, or null when it does not exist.
        /// </summary>
        public async Task<Company?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewCompaniesPermission);

            using var db = new AppDbContext();

            IQueryable<Company> query = db.Companies.AsNoTracking().Where(c => c.Id == id);

            if (!IsGlobalAdmin)
            {
                int userId = RequireCurrentUserId();
                query = query.Where(c => db.UserCompanyAccess.Any(
                    a => a.UserId == userId && a.CompanyId == c.Id && a.CanView));
            }

            return await query.SingleOrDefaultAsync(cancellationToken);
        }

        /// <summary>
        /// Returns the append-only audit history for a company. Access is governed by the same
        /// per-company view rule as company reads.
        /// </summary>
        public async Task<List<CompanyAuditLog>> GetAuditHistoryAsync(
            int companyId,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewCompaniesPermission);

            if (companyId <= 0)
            {
                return new List<CompanyAuditLog>();
            }

            using var db = new AppDbContext();

            if (!await HasCompanyAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken))
            {
                return new List<CompanyAuditLog>();
            }

            return await db.CompanyAuditLogs
                .AsNoTracking()
                .Where(a => a.CompanyId == companyId)
                .OrderByDescending(a => a.OccurredAtUtc)
                .ThenByDescending(a => a.Id)
                .Take(200)
                .ToListAsync(cancellationToken);
        }

        /// <summary>
        /// Existing CompanyWindow call site compatibility wrapper.
        /// Throws on failure so the existing exception-based UI flow continues to work.
        /// </summary>
        public async Task AddCompanyAsync(Company company)
        {
            CompanyOperationResult result = await CreateAsync(company);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.Message);
            }
        }

        /// <summary>
        /// Creates a company using validated, normalized values and UTC creation timestamp.
        /// </summary>
        public async Task<CompanyOperationResult> CreateAsync(
            Company company,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(CreateCompanyPermission);

            if (company is null)
            {
                return CompanyOperationResult.Fail("Company information is required.");
            }

            if (!TryBuildValidatedValues(company, out Company values, out string error))
            {
                return CompanyOperationResult.Fail(error);
            }

            try
            {
                using var db = new AppDbContext();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                if (!await db.WholesalerProfiles
                        .AnyAsync(p => p.Id == values.WholesalerProfileId, cancellationToken))
                {
                    return CompanyOperationResult.Fail("The selected wholesaler profile does not exist.");
                }

                if (await db.Companies.AnyAsync(
                        c => c.WholesalerProfileId == values.WholesalerProfileId &&
                             c.NormalizedCompanyName == values.NormalizedCompanyName,
                        cancellationToken))
                {
                    return CompanyOperationResult.Fail(DuplicateMessage);
                }

                var entity = new Company
                {
                    WholesalerProfileId = values.WholesalerProfileId,
                    CompanyName = values.CompanyName,
                    NormalizedCompanyName = values.NormalizedCompanyName,
                    OwnerName = values.OwnerName,
                    Phone = values.Phone,
                    Address = values.Address,
                    Email = values.Email,
                    LicenseNumber = values.LicenseNumber,
                    Currency = values.Currency,
                    IsActive = values.IsActive,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = null
                };

                db.Companies.Add(entity);
                await db.SaveChangesAsync(cancellationToken);

                db.CompanyAuditLogs.Add(CreateAuditEntry(
                    entity.Id,
                    "Created",
                    $"Created company '{entity.CompanyName}' for wholesaler profile {entity.WholesalerProfileId}."));

                if (!IsGlobalAdmin && CurrentUserId.HasValue)
                {
                    // The creator receives explicit access to the company they just created so
                    // company-scoped screens remain usable without a separate admin step.
                    db.UserCompanyAccess.Add(new UserCompanyAccess
                    {
                        UserId = CurrentUserId.Value,
                        CompanyId = entity.Id,
                        CanView = true,
                        CanCreate = true,
                        CanEdit = true,
                        CanDelete = true,
                        CreatedAt = DateTime.UtcNow
                    });
                }

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                ApplySavedValues(company, entity);
                return CompanyOperationResult.Ok("Company created.", entity);
            }
            catch (DbUpdateConcurrencyException)
            {
                return CompanyOperationResult.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
            {
                return CompanyOperationResult.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return CompanyOperationResult.Fail(DatabaseSaveMessage);
            }
        }

        /// <summary>
        /// Edits business details only. WholesalerProfileId, CreatedAt, IsActive, and historical
        /// relationships are preserved. UpdatedAt is set to UTC.
        /// </summary>
        public async Task<CompanyOperationResult> UpdateAsync(
            Company company,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(EditCompanyPermission);

            if (company is null)
            {
                return CompanyOperationResult.Fail("Company information is required.");
            }

            if (company.Id <= 0)
            {
                return CompanyOperationResult.Fail("A valid company is required.");
            }

            if (company.RowVersion is not { Length: > 0 })
            {
                return CompanyOperationResult.Fail(MissingRowVersionMessage);
            }

            if (!TryBuildValidatedValues(company, out Company values, out string error))
            {
                return CompanyOperationResult.Fail(error);
            }

            try
            {
                using var db = new AppDbContext();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                Company? existing = await db.Companies
                    .SingleOrDefaultAsync(c => c.Id == values.Id, cancellationToken);

                if (existing is null)
                {
                    return CompanyOperationResult.Fail("Company not found.");
                }

                if (!await HasCompanyAccessAsync(db, existing.Id, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return CompanyOperationResult.Fail(CompanyAccessDeniedMessage);
                }

                if (existing.WholesalerProfileId != values.WholesalerProfileId)
                {
                    return CompanyOperationResult.Fail(
                        "The wholesaler profile cannot be changed for an existing company.");
                }

                if (await db.Companies.AnyAsync(
                        c => c.Id != values.Id &&
                             c.WholesalerProfileId == existing.WholesalerProfileId &&
                             c.NormalizedCompanyName == values.NormalizedCompanyName,
                        cancellationToken))
                {
                    return CompanyOperationResult.Fail(DuplicateMessage);
                }

                string changes = DescribeUpdatedFields(existing, values);

                existing.CompanyName = values.CompanyName;
                existing.NormalizedCompanyName = values.NormalizedCompanyName;
                existing.OwnerName = values.OwnerName;
                existing.Phone = values.Phone;
                existing.Address = values.Address;
                existing.Email = values.Email;
                existing.LicenseNumber = values.LicenseNumber;
                existing.Currency = values.Currency;
                existing.UpdatedAt = DateTime.UtcNow;

                // A concurrency token is mandatory for updates (validated above). This prevents
                // an accidental last-write-wins update from a client that did not load the row.
                db.Entry(existing).Property(c => c.RowVersion).OriginalValue = values.RowVersion!;

                db.CompanyAuditLogs.Add(CreateAuditEntry(existing.Id, "Updated", changes));

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                ApplySavedValues(company, existing);
                return CompanyOperationResult.Ok("Company updated.", existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return CompanyOperationResult.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
            {
                return CompanyOperationResult.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return CompanyOperationResult.Fail(DatabaseSaveMessage);
            }
        }

        /// <summary>
        /// Activates a company. No selected-company state is changed by this service.
        /// </summary>
        public async Task<CompanyOperationResult> ActivateAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(DeactivateCompanyPermission);

            if (id <= 0)
            {
                return CompanyOperationResult.Fail("A valid company is required.");
            }

            try
            {
                using var db = new AppDbContext();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                Company? company = await db.Companies
                    .SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

                if (company is null)
                {
                    return CompanyOperationResult.Fail("Company not found.");
                }

                if (!await HasCompanyAccessAsync(db, company.Id, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return CompanyOperationResult.Fail(CompanyAccessDeniedMessage);
                }

                if (company.IsActive)
                {
                    return CompanyOperationResult.Fail("Company is already active. No changes were made.");
                }

                company.IsActive = true;
                company.UpdatedAt = DateTime.UtcNow;
                db.CompanyAuditLogs.Add(CreateAuditEntry(company.Id, "Activated", "Company activated."));

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return CompanyOperationResult.Ok("Company activated.", company);
            }
            catch (DbUpdateConcurrencyException)
            {
                return CompanyOperationResult.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException)
            {
                return CompanyOperationResult.Fail(DatabaseSaveMessage);
            }
        }

        /// <summary>
        /// Deactivates a company without deleting it or touching UserCompanyAccess records.
        /// The last active company for the wholesaler profile cannot be deactivated.
        /// No selected-company state is changed by this service.
        /// </summary>
        public async Task<CompanyOperationResult> DeactivateAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(DeactivateCompanyPermission);

            if (id <= 0)
            {
                return CompanyOperationResult.Fail("A valid company is required.");
            }

            try
            {
                using var db = new AppDbContext();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                int? wholesalerProfileId = await db.Companies
                    .Where(c => c.Id == id)
                    .Select(c => (int?)c.WholesalerProfileId)
                    .SingleOrDefaultAsync(cancellationToken);

                if (wholesalerProfileId is null)
                {
                    return CompanyOperationResult.Fail("Company not found.");
                }

                bool profileLocked = await TryLockWholesalerProfileAsync(
                    db,
                    wholesalerProfileId.Value,
                    cancellationToken);

                if (!profileLocked)
                {
                    return CompanyOperationResult.Fail("The selected wholesaler profile does not exist.");
                }

                Company? company = await db.Companies
                    .SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

                if (company is null)
                {
                    return CompanyOperationResult.Fail("Company not found.");
                }

                if (!await HasCompanyAccessAsync(db, company.Id, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return CompanyOperationResult.Fail(CompanyAccessDeniedMessage);
                }

                if (!company.IsActive)
                {
                    return CompanyOperationResult.Fail("Company is already inactive. No changes were made.");
                }

                int otherActiveCompanies = await db.Companies.CountAsync(
                    c => c.Id != id &&
                         c.WholesalerProfileId == company.WholesalerProfileId &&
                         c.IsActive,
                    cancellationToken);

                if (otherActiveCompanies == 0)
                {
                    return CompanyOperationResult.Fail(
                        "Cannot deactivate the last active company for this wholesaler profile.");
                }

                company.IsActive = false;
                company.UpdatedAt = DateTime.UtcNow;
                db.CompanyAuditLogs.Add(CreateAuditEntry(company.Id, "Deactivated", "Company deactivated."));

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return CompanyOperationResult.Ok("Company deactivated.", company);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (IsSqlServerError(ex, SqlDeadlockErrorNumber))
            {
                return CompanyOperationResult.Fail(DeadlockMessage);
            }
            catch (Exception ex) when (IsSqlServerError(ex, SqlLockTimeoutErrorNumber))
            {
                return CompanyOperationResult.Fail(LockTimeoutMessage);
            }
            catch (DbUpdateConcurrencyException)
            {
                return CompanyOperationResult.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException)
            {
                return CompanyOperationResult.Fail(DatabaseSaveMessage);
            }
        }

        /// <summary>
        /// Serializes company status changes for a wholesaler profile by taking an update lock
        /// on that profile row inside the caller's existing transaction. The lock is held until
        /// the transaction commits or rolls back. The profile id is always parameterized.
        /// </summary>
        private static async Task<bool> TryLockWholesalerProfileAsync(
            AppDbContext db,
            int wholesalerProfileId,
            CancellationToken cancellationToken)
        {
            List<WholesalerProfile> lockedProfiles = await db.WholesalerProfiles
                .FromSqlInterpolated($@"
                    SELECT *
                    FROM [dbo].[WholesalerProfiles] WITH (UPDLOCK, HOLDLOCK)
                    WHERE [Id] = {wholesalerProfileId}")
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            return lockedProfiles.Count > 0;
        }

        private enum CompanyAccessLevel
        {
            View,
            Edit
        }

        private int RequireCurrentUserId()
            => CurrentUserId
               ?? throw new InvalidOperationException("Authentication is required.");

        /// <summary>
        /// Company-level access gate for non-global administrators. Global administrators
        /// bypass the check, matching the existing role model. The check is database-backed
        /// so it cannot be bypassed by a stale in-memory UI snapshot.
        /// </summary>
        private async Task<bool> HasCompanyAccessAsync(
            AppDbContext db,
            int companyId,
            CompanyAccessLevel level,
            CancellationToken cancellationToken)
        {
            if (IsGlobalAdmin)
            {
                return true;
            }

            int? userId = CurrentUserId;
            if (userId is null)
            {
                return false;
            }

            IQueryable<UserCompanyAccess> query = db.UserCompanyAccess
                .Where(a => a.UserId == userId.Value && a.CompanyId == companyId);

            query = level == CompanyAccessLevel.Edit
                ? query.Where(a => a.CanEdit)
                : query.Where(a => a.CanView);

            return await query.AnyAsync(cancellationToken);
        }

        private CompanyAuditLog CreateAuditEntry(int companyId, string action, string details)
        {
            AuthenticatedUser? user = _permissionService.Context.CurrentUser;

            return new CompanyAuditLog
            {
                CompanyId = companyId,
                Action = action,
                OccurredAtUtc = DateTime.UtcNow,
                ChangedByUserId = user?.UserId,
                ChangedByUsername = Truncate(user?.Username ?? "system", 100),
                Details = Truncate(details, 2000)
            };
        }

        private static string DescribeUpdatedFields(Company existing, Company values)
        {
            var changes = new List<string>();

            AddIfChanged(changes, "CompanyName", existing.CompanyName, values.CompanyName);
            AddIfChanged(changes, "OwnerName", existing.OwnerName, values.OwnerName);
            AddIfChanged(changes, "Phone", existing.Phone, values.Phone);
            AddIfChanged(changes, "Address", existing.Address, values.Address);
            AddIfChanged(changes, "Email", existing.Email, values.Email);
            AddIfChanged(changes, "LicenseNumber", existing.LicenseNumber, values.LicenseNumber);
            AddIfChanged(changes, "Currency", existing.Currency, values.Currency);

            return changes.Count == 0
                ? "No business fields changed."
                : "Updated fields: " + string.Join("; ", changes);
        }

        private static void AddIfChanged(List<string> changes, string field, string? oldValue, string? newValue)
        {
            if (string.Equals(oldValue, newValue, StringComparison.Ordinal))
            {
                return;
            }

            changes.Add($"{field}: '{Truncate(oldValue, 80)}' -> '{Truncate(newValue, 80)}'");
        }

        private static string Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            {
                return value ?? string.Empty;
            }

            return value[..maxLength];
        }

        /// <summary>
        /// Produces the application-level duplicate-check key.
        /// Rule: Trim() outer whitespace, then ToUpperInvariant(). This is deliberately limited to
        /// the invariant/ASCII-safe case folding used by the application and is NOT a claim of
        /// universal Unicode equivalence with SQL Server UPPER/LTRIM/RTRIM. The database-level
        /// uniqueness guarantee belongs to a separate reviewed migration step.
        /// </summary>
        public static string NormalizeCompanyName(string? companyName)
            => (companyName ?? string.Empty).Trim().ToUpperInvariant();

        private static bool TryBuildValidatedValues(
            Company input,
            out Company values,
            out string error)
        {
            values = new Company
            {
                Id = input.Id,
                WholesalerProfileId = input.WholesalerProfileId,
                CompanyName = (input.CompanyName ?? string.Empty).Trim(),
                OwnerName = TrimOptional(input.OwnerName),
                Phone = TrimOptional(input.Phone),
                Address = TrimOptional(input.Address),
                Email = TrimOptional(input.Email),
                LicenseNumber = TrimOptional(input.LicenseNumber),
                Currency = (input.Currency ?? string.Empty).Trim().ToUpperInvariant(),
                IsActive = input.IsActive,
                CreatedAt = input.CreatedAt,
                UpdatedAt = input.UpdatedAt,
                RowVersion = input.RowVersion
            };
            values.NormalizedCompanyName = NormalizeCompanyName(values.CompanyName);

            if (string.IsNullOrWhiteSpace(values.CompanyName))
            {
                error = "Company name is required.";
                return false;
            }

            if (!TryValidateMaxLength(values.CompanyName, CompanyNameMaxLength, "Company name", out error))
            {
                return false;
            }

            if (!TryValidateMaxLength(
                    values.NormalizedCompanyName,
                    CompanyNameMaxLength,
                    "Normalized company name",
                    out error))
            {
                return false;
            }

            if (values.WholesalerProfileId <= 0)
            {
                error = "A valid wholesaler profile is required.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(values.Currency))
            {
                error = "Currency is required.";
                return false;
            }

            if (!TryValidateMaxLength(values.Currency, CurrencyMaxLength, "Currency", out error))
            {
                return false;
            }

            if (!SupportedCurrencies.Contains(values.Currency))
            {
                error = "Currency must be AFN or USD.";
                return false;
            }

            if (!string.IsNullOrEmpty(values.Email))
            {
                try
                {
                    _ = new MailAddress(values.Email);
                }
                catch (FormatException)
                {
                    error = "Please enter a valid email address.";
                    return false;
                }
            }

            if (!TryValidateMaxLength(values.OwnerName, OwnerNameMaxLength, "Owner name", out error) ||
                !TryValidateMaxLength(values.Phone, PhoneMaxLength, "Phone", out error) ||
                !TryValidateMaxLength(values.Email, EmailMaxLength, "Email", out error) ||
                !TryValidateMaxLength(values.Address, AddressMaxLength, "Address", out error) ||
                !TryValidateMaxLength(values.LicenseNumber, LicenseNumberMaxLength, "License number", out error))
            {
                return false;
            }

            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Applies the WholesalerProfileService TrimToNull rule for validation of optional values.
        /// Stage A Company properties and database columns remain non-nullable, so absent optional
        /// values are persisted as empty strings rather than NULL in this stage.
        /// </summary>
        private static string TrimOptional(string? value)
            => TrimToNull(value) ?? string.Empty;

        private static string? TrimToNull(string? value)
            => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static bool TryValidateMaxLength(
            string? value,
            int maxLength,
            string fieldName,
            out string error)
        {
            if (value is not null && value.Length > maxLength)
            {
                error = $"{fieldName} must be {maxLength} characters or fewer.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool IsSqlServerError(Exception? exception, int errorNumber)
        {
            for (Exception? current = exception; current is not null; current = current.InnerException)
            {
                if (current is SqlException sql && sql.Number == errorNumber)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsUniqueConstraintViolation(DbUpdateException exception)
        {
            for (Exception? current = exception.InnerException; current is not null; current = current.InnerException)
            {
                if (current is SqlException sql &&
                    (sql.Number == 2601 || sql.Number == 2627))
                {
                    return true;
                }
            }

            return false;
        }

        private static void ApplySavedValues(Company target, Company saved)
        {
            target.Id = saved.Id;
            target.WholesalerProfileId = saved.WholesalerProfileId;
            target.CompanyName = saved.CompanyName;
            target.NormalizedCompanyName = saved.NormalizedCompanyName;
            target.OwnerName = saved.OwnerName;
            target.Phone = saved.Phone;
            target.Address = saved.Address;
            target.Email = saved.Email;
            target.LicenseNumber = saved.LicenseNumber;
            target.Currency = saved.Currency;
            target.IsActive = saved.IsActive;
            target.CreatedAt = saved.CreatedAt;
            target.UpdatedAt = saved.UpdatedAt;
            target.RowVersion = saved.RowVersion;
        }
    }
}
