using System.ComponentModel.DataAnnotations.Schema;

namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Immutable posted inventory document. Corrections are separate transactions that
    /// reference this document; posted headers and lines are never edited or deleted.
    /// </summary>
    public class InventoryTransaction
    {
        public long Id { get; set; }

        public int CompanyId { get; set; }

        public string TransactionNumber { get; set; } = string.Empty;

        public InventoryTransactionType TransactionType { get; set; }

        public InventoryTransactionStatus Status { get; set; } = InventoryTransactionStatus.Posted;

        public DateTime TransactionDateUtc { get; set; } = DateTime.UtcNow;

        public string? Reference { get; set; }

        public string? Reason { get; set; }

        public int? CreatedByUserId { get; set; }

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public int? PostedByUserId { get; set; }

        public DateTime? PostedAtUtc { get; set; }

        /// <summary>Set on reversal documents only; the original transaction stays untouched.</summary>
        public int? ReversalOfCompanyId { get; set; }

        public long? ReversalOfTransactionId { get; set; }

        public byte[]? RowVersion { get; set; }

        public ICollection<InventoryTransactionLine> Lines { get; set; } = new List<InventoryTransactionLine>();

        [NotMapped]
        public string TypeName => TransactionType switch
        {
            InventoryTransactionType.OpeningStock => "Opening Stock",
            InventoryTransactionType.StockIn => "Stock In",
            InventoryTransactionType.StockOut => "Stock Out",
            InventoryTransactionType.Transfer => "Transfer",
            InventoryTransactionType.Adjustment => "Adjustment",
            InventoryTransactionType.Reversal => "Reversal",
            _ => "Inventory"
        };

        [NotMapped]
        public string StatusName => HasReversal && Status == InventoryTransactionStatus.Posted
            ? "Reversed"
            : Status.ToString();

        [NotMapped]
        public string? WarehouseNames { get; set; }

        [NotMapped]
        public string? MedicineNames { get; set; }

        [NotMapped]
        public string? BatchNumbers { get; set; }

        [NotMapped]
        public string CreatedByUsername { get; set; } = "system";

        [NotMapped]
        public string PostedByUsername { get; set; } = "system";

        [NotMapped]
        public bool HasReversal { get; set; }

        [NotMapped]
        public string? ReversalSourceNumber { get; set; }
    }
}
