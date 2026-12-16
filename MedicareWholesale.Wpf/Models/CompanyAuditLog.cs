namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Immutable audit record for company lifecycle changes. Rows are append-only and are
    /// written by CompanyService inside the same transaction as the company change.
    /// </summary>
    public class CompanyAuditLog
    {
        public long Id { get; set; }

        public int CompanyId { get; set; }

        public string Action { get; set; } = string.Empty;

        public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

        public int? ChangedByUserId { get; set; }

        public string ChangedByUsername { get; set; } = string.Empty;

        public string Details { get; set; } = string.Empty;
    }
}
