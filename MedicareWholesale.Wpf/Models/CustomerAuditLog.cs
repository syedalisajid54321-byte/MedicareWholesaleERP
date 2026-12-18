namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Append-only audit record for customer lifecycle changes. Written by CustomerService
    /// inside the same transaction as the customer change.
    /// </summary>
    public class CustomerAuditLog
    {
        public long Id { get; set; }

        public int CustomerId { get; set; }

        public string Action { get; set; } = string.Empty;

        public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

        public int? ChangedByUserId { get; set; }

        public string ChangedByUsername { get; set; } = string.Empty;

        public string Details { get; set; } = string.Empty;
    }
}
