using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Wpf.Services
{
    /// <summary>
    /// Company-scoped batch management. A batch always belongs to a medicine owned by the
    /// same company; expiry and manufacturing dates must be internally consistent.
    /// </summary>
    public sealed class BatchService
    {
        private const string ViewPermission = "inventory.manage";
        private const string ManagePermission = "inventory.manage";

        private const int BatchNumberMaxLength = 60;
        private const decimal PriceMax = 999_999_999_999_999.99m;

        private const string DuplicateMessage =
            "This batch number already exists for the selected medicine.";
        private const string ConcurrencyMessage =
            "This batch was changed by another user. Reload it and try again.";
        private const string MissingRowVersionMessage =
            "This batch record is missing its concurrency token. Reload the batch and try again.";
        private const string AccessDeniedMessage =
            "You do not have access to this company.";
        private const string DatabaseSaveMessage =
            "The batch could not be saved because the database rejected the change.";

        private readonly PermissionService _permissionService;
        private readonly CompanyAccessService _access;

        public BatchService(PermissionService permissionService, CompanyAccessService access)
        {
            _permissionService = permissionService;
            _access = access;
        }

        public async Task<List<Batch>> GetByMedicineAsync(
            int companyId,
            int medicineId,
            bool includeInactive = false,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = new AppDbContext();

            if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken))
            {
                throw new InvalidOperationException(AccessDeniedMessage);
            }

            IQueryable<Batch> query = db.Batches
                .AsNoTracking()
                .Where(b => b.CompanyId == companyId && b.MedicineId == medicineId);

            if (!includeInactive)
            {
                query = query.Where(b => b.IsActive);
            }

            var batches = await query
                .OrderBy(b => b.ExpiryDate)
                .ThenBy(b => b.BatchNumber)
                .ToListAsync(cancellationToken);

            await AttachMedicineNamesAsync(db, batches, cancellationToken);
            return batches;
        }

        public async Task<List<Batch>> GetAllAsync(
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

            IQueryable<Batch> query = db.Batches
                .AsNoTracking()
                .Where(b => b.CompanyId == companyId);

            if (!includeInactive)
            {
                query = query.Where(b => b.IsActive);
            }

            var batches = await query
                .OrderBy(b => b.ExpiryDate)
                .ThenBy(b => b.BatchNumber)
                .ToListAsync(cancellationToken);

            await AttachMedicineNamesAsync(db, batches, cancellationToken);
            return batches;
        }

        public async Task<List<Batch>> SearchAsync(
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

            IQueryable<Batch> query = db.Batches
                .AsNoTracking()
                .Where(b => b.CompanyId == companyId);

            if (!includeInactive)
            {
                query = query.Where(b => b.IsActive);
            }

            string term = TextRules.Clean(searchText);
            if (term.Length > 0)
            {
                query = query.Where(b =>
                    b.BatchNumber.Contains(term) ||
                    b.NormalizedBatchNumber.Contains(term) ||
                    db.Medicines.Any(m =>
                        m.MedicineId == b.MedicineId &&
                        m.CompanyId == companyId &&
                        m.MedicineName.Contains(term)));
            }

            var batches = await query
                .OrderBy(b => b.ExpiryDate)
                .ThenBy(b => b.BatchNumber)
                .ToListAsync(cancellationToken);

            await AttachMedicineNamesAsync(db, batches, cancellationToken);
            return batches;
        }

        public async Task<ServiceResult<Batch>> CreateAsync(
            int companyId,
            Batch input,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ManagePermission);

            if (input is null)
            {
                return ServiceResult<Batch>.Fail("Batch information is required.");
            }

            if (!TryBuildValidated(input, out Batch values, out string error))
            {
                return ServiceResult<Batch>.Fail(error);
            }

            try
            {
                using var db = new AppDbContext();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Create, cancellationToken))
                {
                    return ServiceResult<Batch>.Fail(AccessDeniedMessage);
                }

                string? medicineError = await ValidateMedicineAsync(
                    db, companyId, values.MedicineId, requireActive: true, cancellationToken);

                if (medicineError is not null)
                {
                    return ServiceResult<Batch>.Fail(medicineError);
                }

                bool duplicate = await db.Batches.AnyAsync(
                    b => b.CompanyId == companyId &&
                         b.MedicineId == values.MedicineId &&
                         b.NormalizedBatchNumber == values.NormalizedBatchNumber,
                    cancellationToken);

                if (duplicate)
                {
                    return ServiceResult<Batch>.Fail(DuplicateMessage);
                }

                var entity = new Batch
                {
                    CompanyId = companyId,
                    MedicineId = values.MedicineId,
                    BatchNumber = values.BatchNumber,
                    NormalizedBatchNumber = values.NormalizedBatchNumber,
                    ManufacturingDate = values.ManufacturingDate,
                    ExpiryDate = values.ExpiryDate,
                    PurchasePrice = values.PurchasePrice,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                db.Batches.Add(entity);
                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Batch>.Ok("Batch created.", entity);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                return ServiceResult<Batch>.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Batch>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<Batch>> UpdateAsync(
            int companyId,
            Batch input,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ManagePermission);

            if (input is null || input.Id <= 0)
            {
                return ServiceResult<Batch>.Fail("A valid batch is required.");
            }

            if (input.RowVersion is not { Length: > 0 } rowVersion)
            {
                return ServiceResult<Batch>.Fail(MissingRowVersionMessage);
            }

            if (!TryBuildValidated(input, out Batch values, out string error))
            {
                return ServiceResult<Batch>.Fail(error);
            }

            try
            {
                using var db = new AppDbContext();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<Batch>.Fail(AccessDeniedMessage);
                }

                Batch? existing = await db.Batches
                    .SingleOrDefaultAsync(
                        b => b.Id == input.Id && b.CompanyId == companyId,
                        cancellationToken);

                if (existing is null)
                {
                    return ServiceResult<Batch>.Fail("Batch not found.");
                }

                string? medicineError = await ValidateMedicineAsync(
                    db, companyId, values.MedicineId, requireActive: false, cancellationToken);

                if (medicineError is not null)
                {
                    return ServiceResult<Batch>.Fail(medicineError);
                }

                bool duplicate = await db.Batches.AnyAsync(
                    b => b.CompanyId == companyId &&
                         b.MedicineId == values.MedicineId &&
                         b.NormalizedBatchNumber == values.NormalizedBatchNumber &&
                         b.Id != input.Id,
                    cancellationToken);

                if (duplicate)
                {
                    return ServiceResult<Batch>.Fail(DuplicateMessage);
                }

                existing.MedicineId = values.MedicineId;
                existing.BatchNumber = values.BatchNumber;
                existing.NormalizedBatchNumber = values.NormalizedBatchNumber;
                existing.ManufacturingDate = values.ManufacturingDate;
                existing.ExpiryDate = values.ExpiryDate;
                existing.PurchasePrice = values.PurchasePrice;
                existing.UpdatedAt = DateTime.UtcNow;

                db.Entry(existing).Property(b => b.RowVersion).OriginalValue = rowVersion;

                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Batch>.Ok("Batch updated.", existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Batch>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                return ServiceResult<Batch>.Fail(DuplicateMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Batch>.Fail(DatabaseSaveMessage);
            }
        }

        public async Task<ServiceResult<Batch>> SetActiveAsync(
            int companyId,
            int batchId,
            bool isActive,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ManagePermission);

            if (batchId <= 0)
            {
                return ServiceResult<Batch>.Fail("A valid batch is required.");
            }

            try
            {
                using var db = new AppDbContext();

                if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.Edit, cancellationToken))
                {
                    return ServiceResult<Batch>.Fail(AccessDeniedMessage);
                }

                Batch? existing = await db.Batches
                    .SingleOrDefaultAsync(
                        b => b.Id == batchId && b.CompanyId == companyId,
                        cancellationToken);

                if (existing is null)
                {
                    return ServiceResult<Batch>.Fail("Batch not found.");
                }

                if (existing.IsActive == isActive)
                {
                    return ServiceResult<Batch>.Fail(
                        isActive
                            ? "Batch is already active. No changes were made."
                            : "Batch is already inactive. No changes were made.");
                }

                if (!isActive && await HasStockAsync(db, companyId, batchId, cancellationToken))
                {
                    return ServiceResult<Batch>.Fail(
                        "This batch still holds stock and cannot be deactivated.");
                }

                existing.IsActive = isActive;
                existing.UpdatedAt = DateTime.UtcNow;

                await db.SaveChangesAsync(cancellationToken);

                return ServiceResult<Batch>.Ok(
                    isActive ? "Batch activated." : "Batch deactivated.",
                    existing);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ServiceResult<Batch>.Fail(ConcurrencyMessage);
            }
            catch (DbUpdateException)
            {
                return ServiceResult<Batch>.Fail(DatabaseSaveMessage);
            }
        }

        private static async Task<string?> ValidateMedicineAsync(
            AppDbContext db,
            int companyId,
            int medicineId,
            bool requireActive,
            CancellationToken cancellationToken)
        {
            Medicine? medicine = await db.Medicines
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    m => m.MedicineId == medicineId && m.CompanyId == companyId,
                    cancellationToken);

            if (medicine is null)
            {
                return "The selected medicine does not exist for the active company.";
            }

            if (requireActive && !medicine.IsActive)
            {
                return "The selected medicine is inactive. Choose an active medicine.";
            }

            return null;
        }

        private static Task<bool> HasStockAsync(
            AppDbContext db,
            int companyId,
            int batchId,
            CancellationToken cancellationToken)
            => db.InventoryStocks.AnyAsync(
                s => s.CompanyId == companyId &&
                     s.BatchId == batchId &&
                     s.Quantity > 0,
                cancellationToken);

        private static async Task AttachMedicineNamesAsync(
            AppDbContext db,
            List<Batch> batches,
            CancellationToken cancellationToken)
        {
            var medicineIds = batches
                .Select(b => b.MedicineId)
                .Distinct()
                .ToList();

            if (medicineIds.Count == 0)
            {
                return;
            }

            var names = await db.Medicines
                .AsNoTracking()
                .Where(m => medicineIds.Contains(m.MedicineId))
                .Select(m => new { m.MedicineId, m.MedicineName })
                .ToDictionaryAsync(m => m.MedicineId, m => m.MedicineName, cancellationToken);

            foreach (Batch batch in batches)
            {
                if (names.TryGetValue(batch.MedicineId, out string? name))
                {
                    batch.MedicineName = name;
                }
            }
        }

        private static bool TryBuildValidated(
            Batch input,
            out Batch values,
            out string error)
        {
            values = new Batch
            {
                MedicineId = input.MedicineId,
                BatchNumber = TextRules.Clean(input.BatchNumber),
                ManufacturingDate = input.ManufacturingDate,
                ExpiryDate = input.ExpiryDate,
                PurchasePrice = input.PurchasePrice
            };

            values.NormalizedBatchNumber = TextRules.Normalize(values.BatchNumber);

            if (values.MedicineId <= 0)
            {
                error = "Select a medicine for the batch.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(values.BatchNumber))
            {
                error = "Batch number is required.";
                return false;
            }

            if (!TextRules.TryMaxLength(
                    values.BatchNumber,
                    BatchNumberMaxLength,
                    "Batch number",
                    out error))
            {
                return false;
            }

            if (values.ExpiryDate == default)
            {
                error = "Expiry date is required.";
                return false;
            }

            if (values.ManufacturingDate is DateOnly manufactured &&
                manufactured > values.ExpiryDate)
            {
                error = "Manufacturing date cannot be after the expiry date.";
                return false;
            }

            if (values.PurchasePrice < 0 || values.PurchasePrice > PriceMax)
            {
                error = "Purchase price must be between 0 and 999,999,999,999,999.99.";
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
