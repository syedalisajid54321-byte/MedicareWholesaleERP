namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Company-scoped supplier master record. Financial fields use decimal(18,2).
    /// OpeningBalance is user-owned at creation; TransactionBalance and CurrentBalance are
    /// system-owned and are never accepted from a Phase 8 UI/service request.
    /// </summary>
    public class Supplier
    {
        public int SupplierId { get; set; }

        public int CompanyId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string NormalizedName { get; set; } = string.Empty;

        public string? ContactPerson { get; set; }

        public string? Phone { get; set; }

        public string? AlternativePhone { get; set; }

        public string? Email { get; set; }

        public string? Address { get; set; }

        public string? City { get; set; }

        public string? Country { get; set; }

        public decimal OpeningBalance { get; set; }

        /// <summary>System-owned transaction-derived balance. Phase 8 posts no transactions.</summary>
        public decimal TransactionBalance { get; set; }

        /// <summary>OpeningBalance + TransactionBalance; maintained by the service layer.</summary>
        public decimal CurrentBalance { get; set; }

        public string? Notes { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }

        public byte[]? RowVersion { get; set; }
    }
}
