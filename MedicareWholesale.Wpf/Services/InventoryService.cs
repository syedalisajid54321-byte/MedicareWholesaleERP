using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Wpf.Services
{
    public enum StockFilter
    {
        All,
        LowStock,
        ExpiringSoon,
        Expired,
        OutOfStock
    }

    /// <summary>
    /// Company-scoped read model for current stock balances. Quantities are never changed
    /// here; every balance change goes through <see cref="InventoryTransactionService"/>,
    /// which posts immutable transaction header and movement lines atomically.
    /// </summary>
    public sealed class InventoryService
    {
        private const string ViewPermission = "inventory.transactions.view";
        private const string AccessDeniedMessage = "You do not have access to this company.";

        private readonly PermissionService _permissionService;
        private readonly CompanyAccessService _access;

        public InventoryService(PermissionService permissionService, CompanyAccessService access)
        {
            _permissionService = permissionService;
            _access = access;
        }

        public async Task<List<InventoryStock>> GetAllAsync(
            int companyId,
            CancellationToken cancellationToken = default)
            => await GetOverviewAsync(
                companyId,
                null,
                null,
                StockFilter.All,
                90,
                cancellationToken);

        /// <summary>
        /// Returns the stock ledger with display values, reorder thresholds and expiry
        /// monitoring applied. Search and filtering remain inside the company boundary.
        /// </summary>
        public async Task<List<InventoryStock>> GetOverviewAsync(
            int companyId,
            string? searchText,
            int? warehouseId,
            StockFilter filter,
            int expiryWarningDays = 90,
            CancellationToken cancellationToken = default)
        {
            _permissionService.EnsurePermission(ViewPermission);

            using var db = new AppDbContext();

            if (!await _access.HasAccessAsync(db, companyId, CompanyAccessLevel.View, cancellationToken))
            {
                throw new InvalidOperationException(AccessDeniedMessage);
            }

            IQueryable<InventoryStock> query = db.InventoryStocks
                .AsNoTracking()
                .Where(s => s.CompanyId == companyId);

            if (warehouseId is int selectedWarehouseId)
            {
                query = query.Where(s => s.WarehouseId == selectedWarehouseId);
            }

            var stocks = await query
                .OrderBy(s => s.WarehouseId)
                .ThenBy(s => s.BatchId)
                .ToListAsync(cancellationToken);

            await AttachDisplayFieldsAsync(
                db,
                stocks,
                Math.Clamp(expiryWarningDays, 1, 365),
                cancellationToken);

            string term = TextRules.Clean(searchText);
            IEnumerable<InventoryStock> result = stocks;

            if (term.Length > 0)
            {
                result = result.Where(s =>
                    (s.MedicineName ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (s.BatchNumber ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (s.WarehouseName ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            result = filter switch
            {
                StockFilter.LowStock => result.Where(s => s.IsLowStock),
                StockFilter.ExpiringSoon => result.Where(s => s.IsExpiringSoon || s.IsExpired),
                StockFilter.Expired => result.Where(s => s.IsExpired),
                StockFilter.OutOfStock => result.Where(s => s.Quantity <= 0),
                _ => result
            };

            return result
                .OrderByDescending(s => s.IsExpired)
                .ThenBy(s => s.DaysToExpiry)
                .ThenBy(s => s.MedicineName)
                .ThenBy(s => s.BatchNumber)
                .ToList();
        }

        private static async Task AttachDisplayFieldsAsync(
            AppDbContext db,
            List<InventoryStock> stocks,
            int expiryWarningDays,
            CancellationToken cancellationToken)
        {
            if (stocks.Count == 0)
            {
                return;
            }

            var warehouseIds = stocks.Select(s => s.WarehouseId).Distinct().ToList();
            var batchIds = stocks.Select(s => s.BatchId).Distinct().ToList();

            var warehouses = await db.Warehouses
                .AsNoTracking()
                .Where(w => warehouseIds.Contains(w.Id))
                .Select(w => new { w.Id, w.Name })
                .ToDictionaryAsync(w => w.Id, w => w.Name, cancellationToken);

            var batches = await db.Batches
                .AsNoTracking()
                .Where(b => batchIds.Contains(b.Id))
                .Select(b => new
                {
                    b.Id,
                    b.BatchNumber,
                    b.ExpiryDate,
                    b.MedicineId
                })
                .ToDictionaryAsync(b => b.Id, cancellationToken);

            var medicineIds = batches.Values.Select(b => b.MedicineId).Distinct().ToList();

            var medicines = await db.Medicines
                .AsNoTracking()
                .Where(m => medicineIds.Contains(m.MedicineId))
                .Select(m => new
                {
                    m.MedicineId,
                    m.MedicineName,
                    m.ReorderLevel
                })
                .ToDictionaryAsync(m => m.MedicineId, cancellationToken);

            DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);

            foreach (InventoryStock stock in stocks)
            {
                if (warehouses.TryGetValue(stock.WarehouseId, out string? warehouseName))
                {
                    stock.WarehouseName = warehouseName;
                }

                if (!batches.TryGetValue(stock.BatchId, out var batch))
                {
                    continue;
                }

                stock.BatchNumber = batch.BatchNumber;
                stock.ExpiryDate = batch.ExpiryDate;
                stock.DaysToExpiry = batch.ExpiryDate.DayNumber - today.DayNumber;
                stock.IsExpired = batch.ExpiryDate < today;
                stock.IsExpiringSoon = !stock.IsExpired && stock.DaysToExpiry <= expiryWarningDays;

                if (medicines.TryGetValue(batch.MedicineId, out var medicine))
                {
                    stock.MedicineName = medicine.MedicineName;
                    stock.ReorderLevel = medicine.ReorderLevel;
                }
            }
        }

        internal static bool IsUniqueViolation(DbUpdateException ex)
            => ex.InnerException is SqlException sql &&
               (sql.Number == 2601 || sql.Number == 2627);
    }
}
