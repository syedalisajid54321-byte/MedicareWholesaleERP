using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Global customer account management. One customer identity is shared across companies;
    /// every call still checks the caller's access to the selected active company. Customers
    /// are deactivated, never deleted. Opening balance and credit limit are master-data values;
    /// TransactionBalance and CurrentBalance are system-owned derived values.
    /// </summary>
    public sealed class CustomerService
    {
        private const string ViewPermission = "customers.view";
        private const string CreatePermission = "customers.create";
        private const string EditPermission = "customers.edit";
        private const string DeactivatePermission = "customers.deactivate";

        private const int NameMaxLength = 200;
        private const int ContactMaxLength = 150;
        private const int PhoneMaxLength = 30;
        private const int EmailMaxLength = 150;
        private const int AddressMaxLength = 300;
        private const int CityMaxLength = 100;
        private const int CountryMaxLength = 100;
        private const int NotesMaxLength = 1000;

        private const string DuplicateMessage =
            "A customer with this name already exists.";
        private const string ConcurrencyMessage =
            "This customer was changed by another user. Reload it and try again.";
        private const string MissingRowVersionMessage =
            "This customer record is missing its concurrency token. Reload the customer and try again.";
        private const string AccessDeniedMessage =
            "You do not have access to this company.";
        private const string DatabaseSaveMessage =
            "The customer could not be saved because the database rejected the change.";

        private readonly PermissionService _permissionService;
        private readonly CompanyAccessService _access;
        private readonly Func<AppDbContext> _contextFactory;

        public CustomerService(
            PermissionService permissionService,
            CompanyAccessService access,
            Func<AppDbContext>? contextFactory = null)
        {
            _permissionService = permissionService ?? throw new ArgumentNullException(nameof(permissionService));
            _access = access ?? throw new ArgumentNullException(nameof(access));
            _contextFactory = contextFactory ?? (() => new AppDbContext());
        }

        public async Task<List<Customer>> GetAllAsync(
            int companyId,
            bool includeInactive = false,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = _contextFactory();
            await RequireAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken);

            IQueryable<Customer> query = db.Customers.AsNoTracking();
            if (!includeInactive)
            {
                query = query.Where(c => c.IsActive);
            }

            return await query.OrderBy(c => c.Name).ToListAsync(cancellationToken);
        }

        public async Task<List<Customer>> SearchAsync(
            int companyId,
            string? searchText,
            bool includeInactive = false,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = _contextFactory();
            await RequireAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken);

            IQueryable<Customer> query = db.Customers.AsNoTracking();
            if (!includeInactive)
            {
                query = query.Where(c => c.IsActive);
            }

            string term = TextRules.Clean(searchText);
            string normalizedTerm = TextRules.Normalize(term);
            if (term.Length > 0)
            {
                query = query.Where(c =>
                    c.Name.Contains(term) ||
                    c.NormalizedName.Contains(normalizedTerm) ||
                    (c.ContactPerson ?? string.Empty).Contains(term) ||
                    (c.Phone ?? string.Empty).Contains(term) ||
                    (c.AlternativePhone ?? string.Empty).Contains(term) ||
                    (c.Email ?? string.Empty).Contains(term) ||
                    (c.City ?? string.Empty).Contains(term) ||
                    (c.Country ?? string.Empty).Contains(term));
            }

            return await query.OrderBy(c => c.Name).ToListAsync(cancellationToken);
        }

        public async Task<Customer?> GetByIdAsync(
            int companyId,
            int customerId,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = _contextFactory();
            await RequireAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken);

            return await db.Customers
                .AsNoTracking()
                .SingleOrDefaultAsync(c => c.CustomerId == customerId, cancellationToken);
        }

        public async Task<ServiceResult<Customer>> CreateAsync(
            int companyId,
            Customer input,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(CreatePermission);

            if (input is null)
            {
                return ServiceResult<Customer>.Fail("Customer information is required.");
            }

            if (!TryBuildValidated(input, out Customer values, out string error))
            {
                return ServiceResult<Customer>.Fail(error);
            }

            try
            {
                using var db = _contextFactory();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Create, cancellationToken))
                {
                    return ServiceResult<Customer>.Fail(AccessDeniedMessage);
                }

                // One customer account across companies: uniqueness is global, not per company.
                if (await db.Customers.AnyAsync(
                        c => c.NormalizedName == values.NormalizedName,
                        cancellationToken))
                {
                    return ServiceResult<Customer>.Fail(DuplicateMessage);
                }

                var entity = new Customer
                {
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
                    CreditLimit = values.CreditLimit,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = null
                };

                db.Customers.Add(entity);
                await db.SaveChangesAsync(cancellationToken);

                db.CustomerAuditLogs.Add(CreateAuditEntry(
                    entity.CustomerId,
                    "Created",
                    $"Created customer '{entity.Name}' from company {companyId}."));

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return ServiceResult<Customer>.Ok("Customer created.", entity);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Customer>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException ex) when (PartnerValidation.IsUniqueViolation(ex))
            {
                return ServiceResult<Customer>.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Customer>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<Customer>> UpdateAsync(
            int companyId,
            Customer input,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(EditPermission);

            if (input is null || input.CustomerId <= 0)
            {
                return ServiceResult<Customer>.Fail("A valid customer is required.");
            }

            if (input.RowVersion is not { Length: > 0 } rowVersion)
            {
                return ServiceResult<Customer>.Fail(MissingRowVersionMessage);
            }

            if (!TryBuildValidated(input, out Customer values, out string error))
            {
                return ServiceResult<Customer>.Fail(error);
            }

            try
            {
                using var db = _contextFactory();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<Customer>.Fail(AccessDeniedMessage);
                }

                Customer? existing = await db.Customers
                    .SingleOrDefaultAsync(c => c.CustomerId == input.CustomerId, cancellationToken);

                if (existing is null)
                {
                    return ServiceResult<Customer>.Fail("Customer not found.");
                }

                if (await db.Customers.AnyAsync(
                        c => c.NormalizedName == values.NormalizedName &&
                             c.CustomerId != input.CustomerId,
                        cancellationToken))
                {
                    return ServiceResult<Customer>.Fail(DuplicateMessage);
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
                existing.CreditLimit = values.CreditLimit;
                existing.UpdatedAt = DateTime.UtcNow;
                // financial ownership: opening balance, derived balance, and current balance are unchanged.
                db.Entry(existing).Property(c => c.RowVersion).OriginalValue = rowVersion;

                db.CustomerAuditLogs.Add(CreateAuditEntry(
                    existing.CustomerId,
                    "Updated",
                    $"Updated customer '{existing.Name}' from company {companyId}."));

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return ServiceResult<Customer>.Ok("Customer updated.", existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Customer>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException ex) when (PartnerValidation.IsUniqueViolation(ex))
            {
                return ServiceResult<Customer>.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Customer>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<Customer>> SetActiveAsync(
            int companyId,
            int customerId,
            bool isActive,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(DeactivatePermission);

            if (customerId <= 0)
            {
                return ServiceResult<Customer>.Fail("A valid customer is required.");
            }

            try
            {
                using var db = _contextFactory();
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<Customer>.Fail(AccessDeniedMessage);
                }

                Customer? existing = await db.Customers
                    .SingleOrDefaultAsync(c => c.CustomerId == customerId, cancellationToken);

                if (existing is null)
                {
                    return ServiceResult<Customer>.Fail("Customer not found.");
                }

                if (existing.IsActive == isActive)
                {
                    return ServiceResult<Customer>.Fail(
                        isActive
                            ? "Customer is already active. No changes were made."
                            : "Customer is already inactive. No changes were made.");
                }

                if (!isActive && existing.CurrentBalance != 0m)
                {
                    return ServiceResult<Customer>.Fail(
                        "This customer has an outstanding balance and cannot be deactivated.");
                }

                existing.IsActive = isActive;
                existing.UpdatedAt = DateTime.UtcNow;

                db.CustomerAuditLogs.Add(CreateAuditEntry(
                    existing.CustomerId,
                    isActive ? "Activated" : "Deactivated",
                    isActive ? "Customer activated." : "Customer deactivated."));

                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return ServiceResult<Customer>.Ok(
                    isActive ? "Customer activated." : "Customer deactivated.",
                    existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Customer>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Customer>.Fail(DatabaseSaveMessage);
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

        private CustomerAuditLog CreateAuditEntry(int customerId, string action, string details)
        {
            var user = _permissionService.Context.CurrentUser;
            return new CustomerAuditLog
            {
                CustomerId = customerId,
                Action = action,
                OccurredAtUtc = DateTime.UtcNow,
                ChangedByUserId = user?.UserId,
                ChangedByUsername = user?.Username ?? "system",
                Details = details.Length <= 2000 ? details : details[..2000]
            };
        }

        private static bool TryBuildValidated(
            Customer input,
            out Customer values,
            out string error)
        {
            values = new Customer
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
                OpeningBalance = input.OpeningBalance,
                CreditLimit = input.CreditLimit
            };
            values.NormalizedName = TextRules.Normalize(values.Name);

            if (string.IsNullOrWhiteSpace(values.Name))
            {
                error = "Customer name is required.";
                return false;
            }

            if (!TextRules.TryMaxLength(values.Name, NameMaxLength, "Customer name", out error) ||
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

            if (!PartnerValidation.IsValidMoney(values.CreditLimit))
            {
                error = "Credit limit cannot be negative or have more than two decimal places.";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
