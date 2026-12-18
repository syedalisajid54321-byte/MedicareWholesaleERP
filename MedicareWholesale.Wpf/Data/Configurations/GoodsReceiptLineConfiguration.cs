using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class GoodsReceiptLineConfiguration : IEntityTypeConfiguration<GoodsReceiptLine>
    {
        public void Configure(EntityTypeBuilder<GoodsReceiptLine> builder)
        {
            builder.ToTable("GoodsReceiptLines", "dbo", t =>
            {
                t.HasCheckConstraint("CK_GoodsReceiptLines_Quantity_Positive", "[QuantityReceived] > 0");
                t.HasCheckConstraint("CK_GoodsReceiptLines_UnitCost_NonNegative", "[UnitCost] >= 0");
                t.HasCheckConstraint("CK_GoodsReceiptLines_ExtendedCost_NonNegative", "[ExtendedCost] >= 0");
                t.HasCheckConstraint("CK_GoodsReceiptLines_ExtendedCost_Consistent", "[ExtendedCost] = [QuantityReceived] * [UnitCost]");
            });

            builder.HasKey(x => x.GoodsReceiptLineId);
            builder.Property(x => x.GoodsReceiptLineId).HasColumnName("GoodsReceiptLineId").UseIdentityColumn();

            builder.Property(x => x.CompanyId).HasColumnName("CompanyId").HasColumnType("int").IsRequired();
            builder.Property(x => x.GoodsReceiptId).HasColumnName("GoodsReceiptId").HasColumnType("bigint").IsRequired();
            builder.Property(x => x.PurchaseOrderLineId).HasColumnName("PurchaseOrderLineId").HasColumnType("bigint").IsRequired();
            builder.Property(x => x.MedicineId).HasColumnName("MedicineId").HasColumnType("int").IsRequired();
            builder.Property(x => x.BatchId).HasColumnName("BatchId").HasColumnType("int").IsRequired();
            builder.Property(x => x.InventoryTransactionId).HasColumnName("InventoryTransactionId").HasColumnType("bigint").IsRequired();
            builder.Property(x => x.InventoryTransactionLineId).HasColumnName("InventoryTransactionLineId").HasColumnType("bigint").IsRequired();
            builder.Property(x => x.QuantityReceived).HasColumnName("QuantityReceived").HasColumnType("int").IsRequired();
            builder.Property(x => x.UnitCost).HasColumnName("UnitCost").HasColumnType("decimal(18,2)").HasPrecision(18, 2).IsRequired();
            builder.Property(x => x.ExtendedCost).HasColumnName("ExtendedCost").HasColumnType("decimal(18,2)").HasPrecision(18, 2).IsRequired();
            builder.Property(x => x.RowVersion).HasColumnName("RowVersion").HasColumnType("rowversion").IsRowVersion().IsRequired();

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_GoodsReceiptLines_Companies_CompanyId");

            builder.HasOne<GoodsReceipt>()
                .WithMany(x => x.Lines)
                .HasForeignKey(x => new { x.CompanyId, x.GoodsReceiptId })
                .HasPrincipalKey(x => new { x.CompanyId, x.GoodsReceiptId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_GoodsReceiptLines_Receipts_CompanyId_GoodsReceiptId");

            builder.HasOne<PurchaseOrderLine>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.PurchaseOrderLineId })
                .HasPrincipalKey(x => new { x.CompanyId, x.PurchaseOrderLineId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_GoodsReceiptLines_OrderLines_CompanyId_PurchaseOrderLineId");

            builder.HasOne<Batch>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.MedicineId, x.BatchId })
                .HasPrincipalKey(x => new { x.CompanyId, x.MedicineId, x.Id })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_GoodsReceiptLines_Batches_CompanyId_MedicineId_BatchId");

            builder.HasIndex(x => new { x.CompanyId, x.GoodsReceiptId, x.PurchaseOrderLineId, x.BatchId })
                .IsUnique()
                .HasDatabaseName("UX_GoodsReceiptLines_Receipt_Line_Batch");

            builder.HasIndex(x => new { x.CompanyId, x.PurchaseOrderLineId })
                .HasDatabaseName("IX_GoodsReceiptLines_Company_OrderLine");

            builder.HasIndex(x => new { x.CompanyId, x.MedicineId, x.BatchId })
                .HasDatabaseName("IX_GoodsReceiptLines_Company_Medicine_Batch");
        }
    }
}
