using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Company-scoped supplier management. Suppliers are deactivated, never deleted.
    /// OpeningBalance is supplied by the caller; TransactionBalance and CurrentBalance are
    /// system-owned and are never copied from an incoming request.
    /// </summary>
    public sealed class SupplierService
    {
        private const string ViewPermission = "suppliers.view";
        private const string CreatePermission = "suppliers.create";
        private const string EditPermission = "suppliers.edit";
        private const string DeactivatePermission = "suppliers.deactivate";

        private const int NameMaxLength = 200;
        private const int ContactMaxLength = 150;
        private const int PhoneMaxLength = 30;
        private const int EmailMaxLength = 150;
        private const int AddressMaxLength = 300;
        private const int CityMaxLength = 100;
        private const int CountryMaxLength = 100;
        private const int NotesMaxLength = 1000;

        private const string DuplicateMessage =
            "A supplier with this name already exists for the active company.";
        private const string ConcurrencyMessage =
            "This supplier was changed by another user. Reload it and try again.";
        private const string MissingRowVersionMessage =
            "This supplier record is missing its concurrency token. Reload the supplier and try again.";
        private const string AccessDeniedMessage =
            "You do not have access to this company.";
        private const string DatabaseSaveMessage =
            "The supplier could not be saved because the database rejected the change.";

        private readonly PermissionService _permissionService;
        private readonly CompanyAccessService _access;
        private readonly Func<AppDbContext> _contextFactory;

        public SupplierService(
            PermissionService permissionService,
            CompanyAccessService access,
            Func<AppDbContext>? contextFactory = null)
        {
            _permissionService = permissionService ?? throw new ArgumentNullException(nameof(permissionService));
            _access = access ?? throw new ArgumentNullException(nameof(access));
            _contextFactory = contextFactory ?? (() => new AppDbContext());
        }

        public async Task<List<Supplier>> GetAllAsync(
            int companyId,
            bool includeInactive = false,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = _contextFactory();
            await RequireAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken);

            IQueryable<Supplier> query = db.Suppliers
                .AsNoTracking()
                .Where(s => s.CompanyId == companyId);

            if (!includeInactive)
            {
                query = query.Where(s => s.IsActive);
            }

            return await query.OrderBy(s => s.Name).ToListAsync(cancellationToken);
        }

        public async Task<List<Supplier>> SearchAsync(
            int companyId,
            string? searchText,
            bool includeInactive = false,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = _contextFactory();
            await RequireAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken);

            IQueryable<Supplier> query = db.Suppliers
                .AsNoTracking()
                .Where(s => s.CompanyId == companyId);

            if (!includeInactive)
            {
                query = query.Where(s => s.IsActive);
            }

            string term = TextRules.Clean(searchText);
            string normalizedTerm = TextRules.Normalize(term);
            if (term.Length > 0)
            {
                query = query.Where(s =>
                    s.Name.Contains(term) ||
                    s.NormalizedName.Contains(normalizedTerm) ||
                    (s.ContactPerson ?? string.Empty).Contains(term) ||
                    (s.Phone ?? string.Empty).Contains(term) ||
                    (s.AlternativePhone ?? string.Empty).Contains(term) ||
                    (s.Email ?? string.Empty).Contains(term) ||
                    (s.City ?? string.Empty).Contains(term) ||
                    (s.Country ?? string.Empty).Contains(term));
            }

            return await query.OrderBy(s => s.Name).ToListAsync(cancellationToken);
        }

        public async Task<Supplier?> GetByIdAsync(
            int companyId,
            int supplierId,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = _contextFactory();
            await RequireAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken);

            return await db.Suppliers
                .AsNoTracking()
                .SingleOrDefaultAsync(s => s.SupplierId == supplierId && s.CompanyId == companyId, cancellationToken);
        }

        public async Task<ServiceResult<Supplier>> CreateAsync(
            int companyId,
            Supplier input,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(CreatePermission);

            if (input is null)
            {
                return ServiceResult<Supplier>.Fail("Supplier information is required.");
            }

            if (!TryBuildValidated(input, out Supplier values, out string error))
            {
                return ServiceResult<Supplier>.Fail(error);
            }

            try
            {
                using var db = _contextFactory();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Create, cancellationToken))
                {
                    return ServiceResult<Supplier>.Fail(AccessDeniedMessage);
                }

                if (await db.Suppliers.AnyAsync(
                        s => s.CompanyId == companyId && s.NormalizedName == values.NormalizedName,
                        cancellationToken))
                {
                    return ServiceResult<Supplier>.Fail(DuplicateMessage);
                }

                var entity = new Supplier
                {
                    CompanyId = companyId,
                    Name = values.Name,
                    NormalizedName = values.NormalizedName,
                    ContactPerson = values.ContactPerson,
                    Phone = values.Phone,
                    AlternativePhone = values.AlternativePhone,
                    Email = values.Email,
                    Address = values.Address,
                    City = values.City,
                    Country = values.Country,
                    Notes = values.Notes,
                    OpeningBalance = values.OpeningBalance,
                    TransactionBalance = 0m,
                    CurrentBalance = values.OpeningBalance,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = null
                };

                db.Suppliers.Add(entity);
                await db.SaveChangesAsync(cancellationToken);

                db.SupplierAuditLogs.Add(CreateAuditEntry(
                    entity.SupplierId,
                    "Created",
                    $"Created supplier '{entity.Name}' for company {companyId}."));

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return ServiceResult<Supplier>.Ok("Supplier created.", entity);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Supplier>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException ex) when (PartnerValidation.IsUniqueViolation(ex))
            {
                return ServiceResult<Supplier>.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Supplier>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<Supplier>> UpdateAsync(
            int companyId,
            Supplier input,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(EditPermission);

            if (input is null || input.SupplierId <= 0)
            {
                return ServiceResult<Supplier>.Fail("A valid supplier is required.");
            }

            if (input.RowVersion is not { Length: > 0 } rowVersion)
            {
                return ServiceResult<Supplier>.Fail(MissingRowVersionMessage);
            }

            if (!TryBuildValidated(input, out Supplier values, out string error))
            {
                return ServiceResult<Supplier>.Fail(error);
            }

            try
            {
                using var db = _contextFactory();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<Supplier>.Fail(AccessDeniedMessage);
                }

                Supplier? existing = await db.Suppliers
                    .SingleOrDefaultAsync(s => s.SupplierId == input.SupplierId && s.CompanyId == companyId, cancellationToken);

                if (existing is null)
                {
                    return ServiceResult<Supplier>.Fail("Supplier not found.");
                }

                if (await db.Suppliers.AnyAsync(
                        s => s.CompanyId == companyId &&
                             s.NormalizedName == values.NormalizedName &&
                             s.SupplierId != input.SupplierId,
                        cancellationToken))
                {
                    return ServiceResult<Supplier>.Fail(DuplicateMessage);
                }

                existing.Name = values.Name;
                existing.NormalizedName = values.NormalizedName;
                existing.ContactPerson = values.ContactPerson;
                existing.Phone = values.Phone;
                existing.AlternativePhone = values.AlternativePhone;
                existing.Email = values.Email;
                existing.Address = values.Address;
                existing.City = values.City;
                existing.Country = values.Country;
                existing.Notes = values.Notes;
                existing.UpdatedAt = DateTime.UtcNow;
                // financial ownership: opening balance, derived balance, and current balance are unchanged.
                db.Entry(existing).Property(s => s.RowVersion).OriginalValue = rowVersion;

                db.SupplierAuditLogs.Add(CreateAuditEntry(
                    existing.SupplierId,
                    "Updated",
                    $"Updated supplier '{existing.Name}'."));

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return ServiceResult<Supplier>.Ok("Supplier updated.", existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Supplier>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException ex) when (PartnerValidation.IsUniqueViolation(ex))
            {
                return ServiceResult<Supplier>.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Supplier>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<Supplier>> SetActiveAsync(
            int companyId,
            int supplierId,
            bool isActive,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(DeactivatePermission);

            if (supplierId <= 0)
            {
                return ServiceResult<Supplier>.Fail("A valid supplier is required.");
            }

            try
            {
                using var db = _contextFactory();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<Supplier>.Fail(AccessDeniedMessage);
                }

                Supplier? existing = await db.Suppliers
                    .SingleOrDefaultAsync(s => s.SupplierId == supplierId && s.CompanyId == companyId, cancellationToken);

                if (existing is null)
                {
                    return ServiceResult<Supplier>.Fail("Supplier not found.");
                }

                if (existing.IsActive == isActive)
                {
                    return ServiceResult<Supplier>.Fail(
                        isActive
                            ? "Supplier is already active. No changes were made."
                            : "Supplier is already inactive. No changes were made.");
                }

                if (!isActive && existing.CurrentBalance != 0m)
                {
                    return ServiceResult<Supplier>.Fail(
                        "This supplier has an outstanding balance and cannot be deactivated.");
                }

                existing.IsActive = isActive;
                existing.UpdatedAt = DateTime.UtcNow;

                db.SupplierAuditLogs.Add(CreateAuditEntry(
                    existing.SupplierId,
                    isActive ? "Activated" : "Deactivated",
                    isActive ? "Supplier activated." : "Supplier deactivated."));

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return ServiceResult<Supplier>.Ok(
                    isActive ? "Supplier activated." : "Supplier deactivated.",
                    existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Supplier>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Supplier>.Fail(DatabaseSaveMessage);
            }
        }

        private async Task RequireAccessAsync(
            AppDbContext db,
            int companyId,
            CompanyAccessLevel level,
            CancellationToken cancellationToken)
        {
            if (!await _access.HasAccessAsync(db, companyId, level, cancellationToken))
            {
                throw new InvalidOperationException(AccessDeniedMessage);
            }
        }

        private SupplierAuditLog CreateAuditEntry(int supplierId, string action, string details)
        {
            var user = _permissionService.Context.CurrentUser;
            return new SupplierAuditLog
            {
                SupplierId = supplierId,
                Action = action,
                OccurredAtUtc = DateTime.UtcNow,
                ChangedByUserId = user?.UserId,
                ChangedByUsername = user?.Username ?? "system",
                Details = details.Length <= 2000 ? details : details[..2000]
            };
        }

        private static bool TryBuildValidated(
            Supplier input,
            out Supplier values,
            out string error)
        {
            values = new Supplier
            {
                Name = TextRules.Clean(input.Name),
                ContactPerson = TextRules.CleanOrNull(input.ContactPerson),
                Phone = TextRules.CleanOrNull(input.Phone),
                AlternativePhone = TextRules.CleanOrNull(input.AlternativePhone),
                Email = TextRules.CleanOrNull(input.Email),
                Address = TextRules.CleanOrNull(input.Address),
                City = TextRules.CleanOrNull(input.City),
                Country = TextRules.CleanOrNull(input.Country),
                Notes = TextRules.CleanOrNull(input.Notes),
                OpeningBalance = input.OpeningBalance
            };
            values.NormalizedName = TextRules.Normalize(values.Name);

            if (string.IsNullOrWhiteSpace(values.Name))
            {
                error = "Supplier name is required.";
                return false;
            }

            if (!TextRules.TryMaxLength(values.Name, NameMaxLength, "Supplier name", out error) ||
                !TextRules.TryMaxLength(values.ContactPerson, ContactMaxLength, "Contact person", out error) ||
                !TextRules.TryMaxLength(values.Phone, PhoneMaxLength, "Phone number", out error) ||
                !TextRules.TryMaxLength(values.AlternativePhone, PhoneMaxLength, "Alternative phone", out error) ||
                !TextRules.TryMaxLength(values.Email, EmailMaxLength, "Email", out error) ||
                !TextRules.TryMaxLength(values.Address, AddressMaxLength, "Address", out error) ||
                !TextRules.TryMaxLength(values.City, CityMaxLength, "City", out error) ||
                !TextRules.TryMaxLength(values.Country, CountryMaxLength, "Country", out error) ||
                !TextRules.TryMaxLength(values.Notes, NotesMaxLength, "Notes", out error))
            {
                return false;
            }

            if (!PartnerValidation.IsValidEmail(values.Email))
            {
                error = "Enter a valid email address.";
                return false;
            }

            if (!PartnerValidation.IsValidMoney(values.OpeningBalance))
            {
                error = "Opening balance cannot be negative or have more than two decimal places.";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
