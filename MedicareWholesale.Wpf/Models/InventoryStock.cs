using System.ComponentModel.DataAnnotations.Schema;

namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Current on-hand quantity for one medicine batch in one company warehouse.
    /// Later phases (purchases, sales, adjustments) post against this row inside a
    /// transaction; Phase 6 exposes the stock record and its opening balance.
    /// </summary>
    public class InventoryStock
    {
        public int Id { get; set; }

        public int CompanyId { get; set; }

        public int WarehouseId { get; set; }

        public int BatchId { get; set; }

        public int Quantity { get; set; }

        public int ReservedQuantity { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        public byte[]? RowVersion { get; set; }

        [NotMapped]
        public string? MedicineName { get; set; }

        [NotMapped]
        public string? BatchNumber { get; set; }

        [NotMapped]
        public DateOnly? ExpiryDate { get; set; }

        [NotMapped]
        public string? WarehouseName { get; set; }

        /// <summary>Quantity not currently reserved for future sales.</summary>
        [NotMapped]
        public int AvailableQuantity => Quantity - ReservedQuantity;

        /// <summary>Reorder threshold copied from the medicine master record for monitoring.</summary>
        [NotMapped]
        public int ReorderLevel { get; set; }

        [NotMapped]
        public int DaysToExpiry { get; set; }

        [NotMapped]
        public bool IsExpired { get; set; }

        [NotMapped]
        public bool IsExpiringSoon { get; set; }

        [NotMapped]
        public bool IsLowStock => ReorderLevel > 0 && AvailableQuantity <= ReorderLevel;

        [NotMapped]
        public string StockStatus => IsExpired
            ? "Expired"
            : Quantity <= 0
                ? "Out of stock"
                : IsExpiringSoon
                    ? "Expiry watch"
                    : IsLowStock
                        ? "Low stock"
                        : "Healthy";
    }
}
