using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class InventoryTransactionLineConfiguration : IEntityTypeConfiguration<InventoryTransactionLine>
    {
        public void Configure(EntityTypeBuilder<InventoryTransactionLine> builder)
        {
            builder.ToTable("InventoryTransactionLines", "dbo", t =>
            {
                t.HasCheckConstraint("CK_InventoryTransactionLines_Quantity_Positive", "[Quantity] > 0");
                t.HasCheckConstraint("CK_InventoryTransactionLines_UnitCost_NonNegative", "[UnitCost] >= 0");
                t.HasCheckConstraint("CK_InventoryTransactionLines_Direction_Range", "[Direction] BETWEEN 0 AND 1");
                t.HasCheckConstraint("CK_InventoryTransactionLines_Before_NonNegative", "[QuantityBefore] >= 0 AND [ReservedQuantityBefore] >= 0");
                t.HasCheckConstraint("CK_InventoryTransactionLines_After_NonNegative", "[QuantityAfter] >= 0 AND [ReservedQuantityAfter] >= 0");
                t.HasCheckConstraint(
                    "CK_InventoryTransactionLines_After_ReservedValid",
                    "[ReservedQuantityAfter] <= [QuantityAfter]");
            });

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id").UseIdentityColumn();

            builder.Property(x => x.CompanyId).HasColumnName("CompanyId").HasColumnType("int").IsRequired();
            builder.Property(x => x.TransactionId).HasColumnName("TransactionId").HasColumnType("bigint").IsRequired();
            builder.Property(x => x.LineNumber).HasColumnName("LineNumber").HasColumnType("int").IsRequired();
            builder.Property(x => x.WarehouseId).HasColumnName("WarehouseId").HasColumnType("int").IsRequired();
            builder.Property(x => x.MedicineId).HasColumnName("MedicineId").HasColumnType("int").IsRequired();
            builder.Property(x => x.BatchId).HasColumnName("BatchId").HasColumnType("int").IsRequired();
            builder.Property(x => x.Direction).HasColumnName("Direction").HasColumnType("int").IsRequired();
            builder.Property(x => x.Quantity).HasColumnName("Quantity").HasColumnType("int").IsRequired();
            builder.Property(x => x.UnitCost).HasColumnName("UnitCost").HasColumnType("decimal(18,2)").HasPrecision(18, 2).IsRequired();
            builder.Property(x => x.QuantityBefore).HasColumnName("QuantityBefore").HasColumnType("int").IsRequired();
            builder.Property(x => x.QuantityAfter).HasColumnName("QuantityAfter").HasColumnType("int").IsRequired();
            builder.Property(x => x.ReservedQuantityBefore).HasColumnName("ReservedQuantityBefore").HasColumnType("int").IsRequired();
            builder.Property(x => x.ReservedQuantityAfter).HasColumnName("ReservedQuantityAfter").HasColumnType("int").IsRequired();

            builder.Property(x => x.Reference)
                .HasColumnName("Reference")
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired(false);

            builder.Property(x => x.Reason)
                .HasColumnName("Reason")
                .HasColumnType("nvarchar(1000)")
                .HasMaxLength(1000)
                .IsRequired(false);

            builder.Property(x => x.RowVersion)
                .HasColumnName("RowVersion")
                .HasColumnType("rowversion")
                .IsRowVersion()
                .IsRequired();

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryTransactionLines_Companies_CompanyId");

            builder.HasOne(x => x.Transaction)
                .WithMany(x => x.Lines)
                .HasForeignKey(x => new { x.CompanyId, x.TransactionId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryTransactionLines_Transactions_CompanyId_TransactionId");

            builder.HasOne<Warehouse>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.WarehouseId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryTransactionLines_Warehouses_CompanyId_WarehouseId");

            builder.HasOne<Medicine>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.MedicineId })
                .HasPrincipalKey(x => new { x.CompanyId, x.MedicineId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryTransactionLines_Medicines_CompanyId_MedicineId");

            builder.HasOne<Batch>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.MedicineId, x.BatchId })
                .HasPrincipalKey(x => new { x.CompanyId, x.MedicineId, x.Id })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryTransactionLines_Batches_CompanyId_MedicineId_BatchId");

            builder.HasIndex(x => new { x.CompanyId, x.TransactionId, x.LineNumber })
                .IsUnique()
                .HasDatabaseName("UX_InventoryTransactionLines_Transaction_LineNumber");

            builder.HasIndex(x => new { x.CompanyId, x.WarehouseId, x.BatchId })
                .HasDatabaseName("IX_InventoryTransactionLines_Company_Warehouse_Batch");

            builder.HasIndex(x => new { x.CompanyId, x.MedicineId, x.BatchId })
                .HasDatabaseName("IX_InventoryTransactionLines_Company_Medicine_Batch");
        }
    }
}
