using System.ComponentModel.DataAnnotations.Schema;

namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Company-owned purchase order. The supplier must belong to the same company.
    /// Financial fields use decimal(18,2); no arbitrary balance edits are accepted.
    /// </summary>
    public class PurchaseOrder
    {
        public long PurchaseOrderId { get; set; }

        public int CompanyId { get; set; }

        public int SupplierId { get; set; }

        public string OrderNumber { get; set; } = string.Empty;

        public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;

        public DateTime OrderDateUtc { get; set; } = DateTime.UtcNow;

        public DateTime? RequiredDateUtc { get; set; }

        public string? Reference { get; set; }

        public string? Notes { get; set; }

        public decimal TotalAmount { get; set; }

        /// <summary>System-owned sum of received line costs. Never accepted from a request.</summary>
        public decimal ReceivedAmount { get; set; }

        public int? CreatedByUserId { get; set; }

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public int? ApprovedByUserId { get; set; }

        public DateTime? ApprovedAtUtc { get; set; }

        public int? CancelledByUserId { get; set; }

        public DateTime? CancelledAtUtc { get; set; }

        public string? CancellationReason { get; set; }

        public byte[]? RowVersion { get; set; }

        public Supplier? Supplier { get; set; }

        public ICollection<PurchaseOrderLine> Lines { get; set; } = new List<PurchaseOrderLine>();

        [NotMapped]
        public decimal RemainingAmount => TotalAmount - ReceivedAmount;

        [NotMapped]
        public string StatusName => Status switch
        {
            PurchaseOrderStatus.Draft => "Draft",
            PurchaseOrderStatus.Approved => "Approved",
            PurchaseOrderStatus.PartiallyReceived => "Partially received",
            PurchaseOrderStatus.Received => "Received",
            PurchaseOrderStatus.Cancelled => "Cancelled",
            _ => "Unknown"
        };

        [NotMapped]
        public string? SupplierName { get; set; }
    }
}
