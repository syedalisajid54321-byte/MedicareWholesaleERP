namespace MedicareWholesale.Wpf.Models
{
    /// <summary>Permanent business meaning of an inventory transaction header.</summary>
    public enum InventoryTransactionType
    {
        OpeningStock = 0,
        StockIn = 1,
        StockOut = 2,
        Transfer = 3,
        Adjustment = 4,
        Reversal = 5
    }

    public enum InventoryTransactionStatus
    {
        Draft = 0,
        Posted = 1,
        Reversed = 2
    }

    /// <summary>Direction of a single stock movement line against an inventory stock row.</summary>
    public enum InventoryMovementDirection
    {
        In = 0,
        Out = 1
    }
}
