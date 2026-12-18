namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Append-only audit record for supplier lifecycle changes. Written by SupplierService
    /// inside the same transaction as the supplier change.
    /// </summary>
    public class SupplierAuditLog
    {
        public long Id { get; set; }

        public int SupplierId { get; set; }

        public string Action { get; set; } = string.Empty;

        public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

        public int? ChangedByUserId { get; set; }

        public string ChangedByUsername { get; set; } = string.Empty;

        public string Details { get; set; } = string.Empty;
    }
}
