using System.ComponentModel.DataAnnotations.Schema;

namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Immutable-after-approval purchase line. UnitCost is the negotiated net cost per unit,
    /// inclusive of any supplier discount or tax, so received cost cannot be double counted.
    /// </summary>
    public class PurchaseOrderLine
    {
        public long PurchaseOrderLineId { get; set; }

        public int CompanyId { get; set; }

        public long PurchaseOrderId { get; set; }

        public int LineNumber { get; set; }

        public int MedicineId { get; set; }

        public int QuantityOrdered { get; set; }

        /// <summary>System-owned sum of goods received against this line.</summary>
        public int QuantityReceived { get; set; }

        public decimal UnitCost { get; set; }

        /// <summary>QuantityOrdered * UnitCost, maintained by the service.</summary>
        public decimal LineTotal { get; set; }

        public byte[]? RowVersion { get; set; }

        [NotMapped]
        public int RemainingQuantity => QuantityOrdered - QuantityReceived;

        [NotMapped]
        public string? MedicineName { get; set; }
    }
}
