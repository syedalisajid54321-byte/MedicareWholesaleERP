namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Per-company, per-day sequence used by the posting engine. Allocation is performed
    /// with UPDLOCK/HOLDLOCK inside the posting transaction to prevent duplicate numbers.
    /// </summary>
    public class InventoryTransactionCounter
    {
        public int CompanyId { get; set; }

        public string DateKey { get; set; } = string.Empty;

        public int NextValue { get; set; }

        public byte[]? RowVersion { get; set; }
    }
}
