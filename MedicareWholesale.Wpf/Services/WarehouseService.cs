using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Company-scoped warehouse management. Warehouses are deactivated rather than
    /// deleted so historical stock records keep a valid reference.
    /// </summary>
    public sealed class WarehouseService
    {
        private const string ViewPermission = "inventory.manage";
        private const string ManagePermission = "inventory.manage";

        private const int NameMaxLength = 120;
        private const int CodeMaxLength = 30;
        private const int AddressMaxLength = 300;

        private const string DuplicateMessage =
            "A warehouse with this name already exists for the active company.";
        private const string ConcurrencyMessage =
            "This warehouse was changed by another user. Reload it and try again.";
        private const string MissingRowVersionMessage =
            "This warehouse record is missing its concurrency token. Reload the warehouse and try again.";
        private const string AccessDeniedMessage =
            "You do not have access to this company.";
        private const string DatabaseSaveMessage =
            "The warehouse could not be saved because the database rejected the change.";

        private readonly PermissionService _permissionService;
        private readonly CompanyAccessService _access;

        public WarehouseService(PermissionService permissionService, CompanyAccessService access)
        {
            _permissionService = permissionService;
            _access = access;
        }

        public async Task<List<Warehouse>> GetAllAsync(
            int companyId,
            bool includeInactive = false,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = new AppDbContext();

            if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken))
            {
                throw new InvalidOperationException(AccessDeniedMessage);
            }

            IQueryable<Warehouse> query = db.Warehouses
                .AsNoTracking()
                .Where(w => w.CompanyId == companyId);

            if (!includeInactive)
            {
                query = query.Where(w => w.IsActive);
            }

            return await query
                .OrderBy(w => w.Name)
                .ToListAsync(cancellationToken);
        }

        public async Task<List<Warehouse>> SearchAsync(
            int companyId,
            string? searchText,
            bool includeInactive = false,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = new AppDbContext();

            if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken))
            {
                throw new InvalidOperationException(AccessDeniedMessage);
            }

            IQueryable<Warehouse> query = db.Warehouses
                .AsNoTracking()
                .Where(w => w.CompanyId == companyId);

            if (!includeInactive)
            {
                query = query.Where(w => w.IsActive);
            }

            string term = TextRules.Clean(searchText);
            if (term.Length > 0)
            {
                query = query.Where(w =>
                    w.Name.Contains(term) ||
                    w.NormalizedName.Contains(term) ||
                    (w.Code ?? string.Empty).Contains(term) ||
                    (w.Address ?? string.Empty).Contains(term));
            }

            return await query
                .OrderBy(w => w.Name)
                .ToListAsync(cancellationToken);
        }

        public async Task<ServiceResult<Warehouse>> CreateAsync(
            int companyId,
            Warehouse input,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ManagePermission);

            if (input is null)
            {
                return ServiceResult<Warehouse>.Fail("Warehouse information is required.");
            }

            if (!TryBuildValidated(input, out string name, out string normalizedName,
                    out string? code, out string? address, out string error))
            {
                return ServiceResult<Warehouse>.Fail(error);
            }

            try
            {
                using var db = new AppDbContext();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Create, cancellationToken))
                {
                    return ServiceResult<Warehouse>.Fail(AccessDeniedMessage);
                }

                bool duplicate = await db.Warehouses.AnyAsync(
                    w => w.CompanyId == companyId && w.NormalizedName == normalizedName,
                    cancellationToken);

                if (duplicate)
                {
                    return ServiceResult<Warehouse>.Fail(DuplicateMessage);
                }

                var entity = new Warehouse
                {
                    CompanyId = companyId,
                    Name = name,
                    NormalizedName = normalizedName,
                    Code = code,
                    Address = address,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                db.Warehouses.Add(entity);
                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Warehouse>.Ok("Warehouse created.", entity);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                return ServiceResult<Warehouse>.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Warehouse>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<Warehouse>> UpdateAsync(
            int companyId,
            Warehouse input,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ManagePermission);

            if (input is null || input.Id <= 0)
            {
                return ServiceResult<Warehouse>.Fail("A valid warehouse is required.");
            }

            if (input.RowVersion is not { Length: > 0 } rowVersion)
            {
                return ServiceResult<Warehouse>.Fail(MissingRowVersionMessage);
            }

            if (!TryBuildValidated(input, out string name, out string normalizedName,
                    out string? code, out string? address, out string error))
            {
                return ServiceResult<Warehouse>.Fail(error);
            }

            try
            {
                using var db = new AppDbContext();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<Warehouse>.Fail(AccessDeniedMessage);
                }

                Warehouse? existing = await db.Warehouses
                    .SingleOrDefaultAsync(w => w.Id == input.Id && w.CompanyId == companyId, cancellationToken);

                if (existing is null)
                {
                    return ServiceResult<Warehouse>.Fail("Warehouse not found.");
                }

                bool duplicate = await db.Warehouses.AnyAsync(
                    w => w.CompanyId == companyId &&
                         w.NormalizedName == normalizedName &&
                         w.Id != input.Id,
                    cancellationToken);

                if (duplicate)
                {
                    return ServiceResult<Warehouse>.Fail(DuplicateMessage);
                }

                existing.Name = name;
                existing.NormalizedName = normalizedName;
                existing.Code = code;
                existing.Address = address;
                existing.UpdatedAt = DateTime.UtcNow;

                db.Entry(existing).Property(w => w.RowVersion).OriginalValue = rowVersion;

                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Warehouse>.Ok("Warehouse updated.", existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Warehouse>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                return ServiceResult<Warehouse>.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Warehouse>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<Warehouse>> SetActiveAsync(
            int companyId,
            int warehouseId,
            bool isActive,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ManagePermission);

            if (warehouseId <= 0)
            {
                return ServiceResult<Warehouse>.Fail("A valid warehouse is required.");
            }

            try
            {
                using var db = new AppDbContext();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<Warehouse>.Fail(AccessDeniedMessage);
                }

                Warehouse? existing = await db.Warehouses
                    .SingleOrDefaultAsync(w => w.Id == warehouseId && w.CompanyId == companyId, cancellationToken);

                if (existing is null)
                {
                    return ServiceResult<Warehouse>.Fail("Warehouse not found.");
                }

                if (existing.IsActive == isActive)
                {
                    return ServiceResult<Warehouse>.Fail(
                        isActive
                            ? "Warehouse is already active. No changes were made."
                            : "Warehouse is already inactive. No changes were made.");
                }

                if (!isActive && await HasStockAsync(db, companyId, warehouseId, cancellationToken))
                {
                    return ServiceResult<Warehouse>.Fail(
                        "This warehouse still holds stock and cannot be deactivated.");
                }

                existing.IsActive = isActive;
                existing.UpdatedAt = DateTime.UtcNow;

                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Warehouse>.Ok(
                    isActive ? "Warehouse activated." : "Warehouse deactivated.",
                    existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Warehouse>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Warehouse>.Fail(DatabaseSaveMessage);
            }
        }

        private static Task<bool> HasStockAsync(
            AppDbContext db,
            int companyId,
            int warehouseId,
            CancellationToken cancellationToken)
            => db.InventoryStocks.AnyAsync(
                s => s.CompanyId == companyId &&
                     s.WarehouseId == warehouseId &&
                     s.Quantity > 0,
                cancellationToken);

        private static bool TryBuildValidated(
            Warehouse input,
            out string name,
            out string normalizedName,
            out string? code,
            out string? address,
            out string error)
        {
            name = TextRules.Clean(input.Name);
            normalizedName = TextRules.Normalize(name);
            code = TextRules.CleanOrNull(input.Code);
            address = TextRules.CleanOrNull(input.Address);

            if (string.IsNullOrWhiteSpace(name))
            {
                error = "Warehouse name is required.";
                return false;
            }

            if (!TextRules.TryMaxLength(name, NameMaxLength, "Warehouse name", out error) ||
                !TextRules.TryMaxLength(code, CodeMaxLength, "Warehouse code", out error) ||
                !TextRules.TryMaxLength(address, AddressMaxLength, "Address", out error))
            {
                return false;
            }

            error = string.Empty;
            return true;
        }

        internal static bool IsUniqueViolation(DbUpdateException ex)
            => ex.InnerException is SqlException sql &&
               (sql.Number == 2601 || sql.Number == 2627);
    }
}
