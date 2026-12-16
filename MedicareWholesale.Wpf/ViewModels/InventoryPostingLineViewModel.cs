using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;

namespace MedicareWholesale.Wpf.ViewModels
{
    /// <summary>
    /// One line in the transaction draft. Concurrency tokens are captured from the
    /// stock read model and sent with the posting request so stale balances are rejected.
    /// </summary>
    public sealed class InventoryPostingLineViewModel
    {
        public int WarehouseId { get; init; }

        public int MedicineId { get; init; }

        public int BatchId { get; init; }

        public InventoryMovementDirection Direction { get; init; }

        public int Quantity { get; init; }

        public decimal UnitCost { get; init; }

        public int? DestinationWarehouseId { get; init; }

        public byte[]? SourceRowVersion { get; init; }

        public byte[]? DestinationRowVersion { get; init; }

        public string SourceWarehouseName { get; init; } = string.Empty;

        public string MedicineName { get; init; } = string.Empty;

        public string BatchNumber { get; init; } = string.Empty;

        public string DestinationWarehouseName { get; init; } = string.Empty;

        public string DirectionName => Direction == InventoryMovementDirection.In ? "IN" : "OUT";

        public InventoryPostingLineRequest ToRequest() => new()
        {
            WarehouseId = WarehouseId,
            MedicineId = MedicineId,
            BatchId = BatchId,
            Direction = Direction,
            Quantity = Quantity,
            UnitCost = UnitCost,
            DestinationWarehouseId = DestinationWarehouseId,
            RowVersion = SourceRowVersion,
            DestinationRowVersion = DestinationRowVersion
        };
    }
}
