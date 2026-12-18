using System.ComponentModel.DataAnnotations.Schema;

namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// One received purchase line. Batch identity and expiry are fixed here and posted to the
    /// Phase 7 inventory ledger in the same database transaction.
    /// </summary>
    public class GoodsReceiptLine
    {
        public long GoodsReceiptLineId { get; set; }

        public int CompanyId { get; set; }

        public long GoodsReceiptId { get; set; }

        public long PurchaseOrderLineId { get; set; }

        public int MedicineId { get; set; }

        public int BatchId { get; set; }

        /// <summary>Phase 7 transaction header and line created for this receipt line.</summary>
        public long InventoryTransactionId { get; set; }

        public long InventoryTransactionLineId { get; set; }

        public int QuantityReceived { get; set; }

        public decimal UnitCost { get; set; }

        public decimal ExtendedCost { get; set; }

        public byte[]? RowVersion { get; set; }

        [NotMapped]
        public string? MedicineName { get; set; }

        [NotMapped]
        public string? BatchNumber { get; set; }
    }
}
