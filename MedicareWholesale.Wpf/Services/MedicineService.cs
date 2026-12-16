using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Company-scoped medicine master data. Every read and write is constrained to the
    /// caller's active company and validated against per-company access. Prices are
    /// non-negative; duplicate normalized names are rejected per company by both a
    /// friendly pre-check and a unique index.
    /// </summary>
    public sealed class MedicineService
    {
        private const string ViewPermission = "medicines.view";
        private const string CreatePermission = "medicines.create";
        private const string EditPermission = "medicines.edit";

        private const int NameMaxLength = 200;
        private const int BrandMaxLength = 200;
        private const int GenericMaxLength = 200;
        private const int CategoryTextMaxLength = 100;
        private const int StrengthMaxLength = 100;
        private const int DosageFormMaxLength = 100;
        private const int BarcodeMaxLength = 100;
        private const int UnitMaxLength = 30;
        private const decimal PriceMax = 999_999_999_999_999.99m;

        private const string DuplicateMessage =
            "A medicine with this name already exists for the active company.";
        private const string ConcurrencyMessage =
            "This medicine was changed by another user. Reload it and try again.";
        private const string MissingRowVersionMessage =
            "This medicine record is missing its concurrency token. Reload the medicine and try again.";
        private const string AccessDeniedMessage =
            "You do not have access to this company.";
        private const string DatabaseSaveMessage =
            "The medicine could not be saved because the database rejected the change.";

        private readonly PermissionService _permissionService;
        private readonly CompanyAccessService _access;

        public MedicineService(PermissionService permissionService, CompanyAccessService access)
        {
            _permissionService = permissionService;
            _access = access;
        }

        public async Task<List<Medicine>> GetAllAsync(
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

            IQueryable<Medicine> query = db.Medicines
                .AsNoTracking()
                .Where(m => m.CompanyId == companyId);

            if (!includeInactive)
            {
                query = query.Where(m => m.IsActive);
            }

            var medicines = await query
                .OrderBy(m => m.MedicineName)
                .ToListAsync(cancellationToken);

            await AttachCategoryNamesAsync(db, medicines, cancellationToken);
            return medicines;
        }

        public Task<List<Medicine>> SearchAsync(
            int companyId,
            string? searchText,
            bool includeInactive = false,
            CancellationToken cancellationToken = default)
            => SearchAsync(companyId, searchText, includeInactive, null, cancellationToken);

        public async Task<List<Medicine>> SearchAsync(
            int companyId,
            string? searchText,
            bool includeInactive,
            int? categoryId,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = new AppDbContext();

            if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken))
            {
                throw new InvalidOperationException(AccessDeniedMessage);
            }

            IQueryable<Medicine> query = db.Medicines
                .AsNoTracking()
                .Where(m => m.CompanyId == companyId);

            if (!includeInactive)
            {
                query = query.Where(m => m.IsActive);
            }

            if (categoryId is int selectedCategoryId)
            {
                query = query.Where(m => m.CategoryId == selectedCategoryId);
            }

            string term = TextRules.Clean(searchText);
            if (term.Length > 0)
            {
                query = query.Where(m =>
                    m.MedicineName.Contains(term) ||
                    m.NormalizedMedicineName.Contains(term) ||
                    m.BrandName.Contains(term) ||
                    m.GenericName.Contains(term) ||
                    m.Barcode.Contains(term) ||
                    (m.Unit ?? string.Empty).Contains(term));
            }

            var medicines = await query
                .OrderBy(m => m.MedicineName)
                .ToListAsync(cancellationToken);

            await AttachCategoryNamesAsync(db, medicines, cancellationToken);
            return medicines;
        }

        public async Task<ServiceResult<Medicine>> CreateAsync(
            int companyId,
            Medicine input,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(CreatePermission);

            if (input is null)
            {
                return ServiceResult<Medicine>.Fail("Medicine information is required.");
            }

            if (!TryBuildValidated(input, out Medicine values, out string error))
            {
                return ServiceResult<Medicine>.Fail(error);
            }

            try
            {
                using var db = new AppDbContext();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Create, cancellationToken))
                {
                    return ServiceResult<Medicine>.Fail(AccessDeniedMessage);
                }

                string? categoryError = await ValidateCategoryAsync(
                    db, companyId, values.CategoryId, values, cancellationToken);

                if (categoryError is not null)
                {
                    return ServiceResult<Medicine>.Fail(categoryError);
                }

                bool duplicate = await db.Medicines.AnyAsync(
                    m => m.CompanyId == companyId &&
                         m.NormalizedMedicineName == values.NormalizedMedicineName,
                    cancellationToken);

                if (duplicate)
                {
                    return ServiceResult<Medicine>.Fail(DuplicateMessage);
                }

                var entity = new Medicine
                {
                    CompanyId = companyId,
                    CategoryId = values.CategoryId,
                    MedicineName = values.MedicineName,
                    NormalizedMedicineName = values.NormalizedMedicineName,
                    BrandName = values.BrandName,
                    GenericName = values.GenericName,
                    Category = values.Category,
                    Strength = values.Strength,
                    DosageForm = values.DosageForm,
                    Barcode = values.Barcode,
                    Unit = values.Unit,
                    ReorderLevel = values.ReorderLevel,
                    PurchasePrice = values.PurchasePrice,
                    SellingPrice = values.SellingPrice,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                db.Medicines.Add(entity);
                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Medicine>.Ok("Medicine created.", entity);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                return ServiceResult<Medicine>.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Medicine>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<Medicine>> UpdateAsync(
            int companyId,
            Medicine input,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(EditPermission);

            if (input is null || input.MedicineId <= 0)
            {
                return ServiceResult<Medicine>.Fail("A valid medicine is required.");
            }

            if (input.RowVersion is not { Length: > 0 } rowVersion)
            {
                return ServiceResult<Medicine>.Fail(MissingRowVersionMessage);
            }

            if (!TryBuildValidated(input, out Medicine values, out string error))
            {
                return ServiceResult<Medicine>.Fail(error);
            }

            try
            {
                using var db = new AppDbContext();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<Medicine>.Fail(AccessDeniedMessage);
                }

                Medicine? existing = await db.Medicines
                    .SingleOrDefaultAsync(
                        m => m.MedicineId == input.MedicineId && m.CompanyId == companyId,
                        cancellationToken);

                if (existing is null)
                {
                    return ServiceResult<Medicine>.Fail("Medicine not found.");
                }

                string? categoryError = await ValidateCategoryAsync(
                    db, companyId, values.CategoryId, values, cancellationToken);

                if (categoryError is not null)
                {
                    return ServiceResult<Medicine>.Fail(categoryError);
                }

                bool duplicate = await db.Medicines.AnyAsync(
                    m => m.CompanyId == companyId &&
                         m.NormalizedMedicineName == values.NormalizedMedicineName &&
                         m.MedicineId != input.MedicineId,
                    cancellationToken);

                if (duplicate)
                {
                    return ServiceResult<Medicine>.Fail(DuplicateMessage);
                }

                existing.CategoryId = values.CategoryId;
                existing.MedicineName = values.MedicineName;
                existing.NormalizedMedicineName = values.NormalizedMedicineName;
                existing.BrandName = values.BrandName;
                existing.GenericName = values.GenericName;
                existing.Category = values.Category;
                existing.Strength = values.Strength;
                existing.DosageForm = values.DosageForm;
                existing.Barcode = values.Barcode;
                existing.Unit = values.Unit;
                existing.ReorderLevel = values.ReorderLevel;
                existing.PurchasePrice = values.PurchasePrice;
                existing.SellingPrice = values.SellingPrice;
                existing.UpdatedAt = DateTime.UtcNow;

                db.Entry(existing).Property(m => m.RowVersion).OriginalValue = rowVersion;

                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Medicine>.Ok("Medicine updated.", existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Medicine>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                return ServiceResult<Medicine>.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Medicine>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<Medicine>> SetActiveAsync(
            int companyId,
            int medicineId,
            bool isActive,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(EditPermission);

            if (medicineId <= 0)
            {
                return ServiceResult<Medicine>.Fail("A valid medicine is required.");
            }

            try
            {
                using var db = new AppDbContext();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<Medicine>.Fail(AccessDeniedMessage);
                }

                Medicine? existing = await db.Medicines
                    .SingleOrDefaultAsync(
                        m => m.MedicineId == medicineId && m.CompanyId == companyId,
                        cancellationToken);

                if (existing is null)
                {
                    return ServiceResult<Medicine>.Fail("Medicine not found.");
                }

                if (existing.IsActive == isActive)
                {
                    return ServiceResult<Medicine>.Fail(
                        isActive
                            ? "Medicine is already active. No changes were made."
                            : "Medicine is already inactive. No changes were made.");
                }

                if (!isActive && await HasStockAsync(db, companyId, medicineId, cancellationToken))
                {
                    return ServiceResult<Medicine>.Fail(
                        "This medicine still holds stock and cannot be deactivated.");
                }

                existing.IsActive = isActive;
                existing.UpdatedAt = DateTime.UtcNow;

                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Medicine>.Ok(
                    isActive ? "Medicine activated." : "Medicine deactivated.",
                    existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Medicine>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Medicine>.Fail(DatabaseSaveMessage);
            }
        }

        private static async Task AttachCategoryNamesAsync(
            AppDbContext db,
            List<Medicine> medicines,
            CancellationToken cancellationToken)
        {
            var categoryIds = medicines
                .Where(m => m.CategoryId.HasValue)
                .Select(m => m.CategoryId!.Value)
                .Distinct()
                .ToList();

            if (categoryIds.Count == 0)
            {
                return;
            }

            var names = await db.Categories
                .AsNoTracking()
                .Where(c => categoryIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name })
                .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

            foreach (Medicine medicine in medicines)
            {
                if (medicine.CategoryId is int id && names.TryGetValue(id, out string? name))
                {
                    medicine.CategoryName = name;
                }
            }
        }

        private static Task<bool> HasStockAsync(
            AppDbContext db,
            int companyId,
            int medicineId,
            CancellationToken cancellationToken)
            => db.InventoryStocks.AnyAsync(
                s => s.CompanyId == companyId &&
                     s.Quantity > 0 &&
                     db.Batches.Any(b => b.Id == s.BatchId && b.MedicineId == medicineId),
                cancellationToken);

        private static async Task<string?> ValidateCategoryAsync(
            AppDbContext db,
            int companyId,
            int? categoryId,
            Medicine values,
            CancellationToken cancellationToken)
        {
            if (categoryId is null)
            {
                return null;
            }

            Category? category = await db.Categories
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    c => c.Id == categoryId.Value && c.CompanyId == companyId,
                    cancellationToken);

            if (category is null)
            {
                return "The selected category does not exist for the active company.";
            }

            if (!category.IsActive)
            {
                return "The selected category is inactive. Choose an active category.";
            }

            // Keep the legacy Category text column aligned with the selected category.
            values.Category = category.Name;
            return null;
        }

        private static bool TryBuildValidated(
            Medicine input,
            out Medicine values,
            out string error)
        {
            values = new Medicine
            {
                MedicineName = TextRules.Clean(input.MedicineName),
                BrandName = TextRules.Clean(input.BrandName),
                GenericName = TextRules.Clean(input.GenericName),
                Category = TextRules.Clean(input.Category),
                Strength = TextRules.Clean(input.Strength),
                DosageForm = TextRules.Clean(input.DosageForm),
                Barcode = TextRules.Clean(input.Barcode),
                Unit = TextRules.CleanOrNull(input.Unit),
                CategoryId = input.CategoryId,
                ReorderLevel = input.ReorderLevel,
                PurchasePrice = input.PurchasePrice,
                SellingPrice = input.SellingPrice
            };

            values.NormalizedMedicineName = TextRules.Normalize(values.MedicineName);

            if (string.IsNullOrWhiteSpace(values.MedicineName))
            {
                error = "Medicine name is required.";
                return false;
            }

            if (!TextRules.TryMaxLength(values.MedicineName, NameMaxLength, "Medicine name", out error) ||
                !TextRules.TryMaxLength(values.BrandName, BrandMaxLength, "Brand name", out error) ||
                !TextRules.TryMaxLength(values.GenericName, GenericMaxLength, "Generic name", out error) ||
                !TextRules.TryMaxLength(values.Category, CategoryTextMaxLength, "Category", out error) ||
                !TextRules.TryMaxLength(values.Strength, StrengthMaxLength, "Strength", out error) ||
                !TextRules.TryMaxLength(values.DosageForm, DosageFormMaxLength, "Dosage form", out error) ||
                !TextRules.TryMaxLength(values.Barcode, BarcodeMaxLength, "Barcode", out error) ||
                !TextRules.TryMaxLength(values.Unit, UnitMaxLength, "Unit", out error))
            {
                return false;
            }

            if (values.ReorderLevel < 0)
            {
                error = "Reorder level cannot be negative.";
                return false;
            }

            if (values.PurchasePrice < 0 || values.PurchasePrice > PriceMax)
            {
                error = "Purchase price must be between 0 and 999,999,999,999,999.99.";
                return false;
            }

            if (values.SellingPrice < 0 || values.SellingPrice > PriceMax)
            {
                error = "Selling price must be between 0 and 999,999,999,999,999.99.";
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
