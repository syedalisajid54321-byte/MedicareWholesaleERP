namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// Purchase order lifecycle. Draft documents may be edited; approved documents may be
    /// received; cancelled and fully received documents are terminal.
    /// </summary>
    public enum PurchaseOrderStatus
    {
        Draft = 0,
        Approved = 1,
        PartiallyReceived = 2,
        Received = 3,
        Cancelled = 4
    }

    /// <summary>Document type stored in the shared per-company purchase number counter.</summary>
    public enum PurchaseDocumentType
    {
        PurchaseOrder = 0,
        GoodsReceipt = 1
    }
}
