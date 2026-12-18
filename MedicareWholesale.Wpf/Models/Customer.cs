namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Global customer account. One customer identity is deliberately shared across companies;
    /// company access is enforced by CustomerService against the active company. Financial
    /// fields use decimal(18,2). OpeningBalance and CreditLimit are master-data values, while
    /// TransactionBalance and CurrentBalance are system-owned derived values.
    /// </summary>
    public class Customer
    {
        public int CustomerId { get; set; }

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

        public decimal CreditLimit { get; set; }

        public string? Notes { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }

        public byte[]? RowVersion { get; set; }
    }
}
