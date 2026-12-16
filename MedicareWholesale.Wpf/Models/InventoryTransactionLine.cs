using System.ComponentModel.DataAnnotations.Schema;

namespace MedicareWholesale.Wpf.Models
{
    /// <summary>
    /// One immutable stock movement. Before/after balances are recorded at posting time so
    /// history can be reconstructed without replaying later transactions.
    /// </summary>
    public class InventoryTransactionLine
    {
        public long Id { get; set; }

        public int CompanyId { get; set; }

        public long TransactionId { get; set; }

        public InventoryTransaction? Transaction { get; set; }

        public int LineNumber { get; set; }

        public int WarehouseId { get; set; }

        public int MedicineId { get; set; }

        public int BatchId { get; set; }

        public InventoryMovementDirection Direction { get; set; }

        public int Quantity { get; set; }

        public decimal UnitCost { get; set; }

        public int QuantityBefore { get; set; }

        public int QuantityAfter { get; set; }

        public int ReservedQuantityBefore { get; set; }

        public int ReservedQuantityAfter { get; set; }

        public string? Reference { get; set; }

        public string? Reason { get; set; }

        public byte[]? RowVersion { get; set; }

        [NotMapped]
        public decimal LineCost => Quantity * UnitCost;

        [NotMapped]
        public string DirectionName => Direction == InventoryMovementDirection.In ? "IN" : "OUT";

        [NotMapped]
        public int QuantityIn => Direction == InventoryMovementDirection.In ? Quantity : 0;

        [NotMapped]
        public int QuantityOut => Direction == InventoryMovementDirection.Out ? Quantity : 0;

        [NotMapped]
        public string? WarehouseName { get; set; }

        [NotMapped]
        public string? MedicineName { get; set; }

        [NotMapped]
        public string? BatchNumber { get; set; }
    }
}
