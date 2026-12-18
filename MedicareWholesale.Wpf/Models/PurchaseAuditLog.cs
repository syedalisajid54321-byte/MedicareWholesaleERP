namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Append-only audit trail for purchase order and goods receipt actions. Audit rows are
    /// written in the same database transaction as the document change.
    /// </summary>
    public class PurchaseAuditLog
    {
        public long Id { get; set; }

        public int CompanyId { get; set; }

        public long? PurchaseOrderId { get; set; }

        public long? GoodsReceiptId { get; set; }

        public string Action { get; set; } = string.Empty;

        public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

        public int? ChangedByUserId { get; set; }

        public string ChangedByUsername { get; set; } = "system";

        public string Details { get; set; } = string.Empty;
    }
}
