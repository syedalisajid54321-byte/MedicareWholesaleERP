namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Per-company, per-day sequence shared by purchase orders and goods receipts. The
    /// production allocator locks the counter row with UPDLOCK/HOLDLOCK inside the document
    /// transaction, matching the Phase 7 inventory-number pattern.
    /// </summary>
    public class PurchaseDocumentCounter
    {
        public int CompanyId { get; set; }

        public PurchaseDocumentType DocumentType { get; set; }

        public string DateKey { get; set; } = string.Empty;

        public int NextValue { get; set; }

        public byte[]? RowVersion { get; set; }
    }
}
