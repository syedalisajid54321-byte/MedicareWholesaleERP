using System.ComponentModel.DataAnnotations.Schema;

namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Posted goods receipt document. Receipts are never edited or deleted; they are the only
    /// Phase 9 event that increases stock and supplier transaction-derived balance.
    /// </summary>
    public class GoodsReceipt
    {
        public long GoodsReceiptId { get; set; }

        public int CompanyId { get; set; }

        public long PurchaseOrderId { get; set; }

        public int SupplierId { get; set; }

        public int WarehouseId { get; set; }

        public string ReceiptNumber { get; set; } = string.Empty;

        /// <summary>Client-supplied idempotency key; unique per company.</summary>
        public string IdempotencyKey { get; set; } = string.Empty;

        /// <summary>Canonical request fingerprint used to detect idempotency-key reuse.</summary>
        public string RequestHash { get; set; } = string.Empty;

        public DateTime ReceivedDateUtc { get; set; } = DateTime.UtcNow;

        public string? Reference { get; set; }

        public string? Notes { get; set; }

        public decimal TotalAmount { get; set; }

        /// <summary>Phase 7 stock document created by this receipt.</summary>
        public long InventoryTransactionId { get; set; }

        public int? CreatedByUserId { get; set; }

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public byte[]? RowVersion { get; set; }

        public ICollection<GoodsReceiptLine> Lines { get; set; } = new List<GoodsReceiptLine>();

        [NotMapped]
        public string? PurchaseOrderNumber { get; set; }

        [NotMapped]
        public string? SupplierName { get; set; }

        [NotMapped]
        public string? WarehouseName { get; set; }

        [NotMapped]
        public bool WasReplayed { get; set; }
    }
}
