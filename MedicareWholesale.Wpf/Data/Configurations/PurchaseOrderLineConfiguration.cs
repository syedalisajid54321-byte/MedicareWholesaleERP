using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<PurchaseOrderLine>
    {
        public void Configure(EntityTypeBuilder<PurchaseOrderLine> builder)
        {
            builder.ToTable("PurchaseOrderLines", "dbo", t =>
            {
                t.HasCheckConstraint("CK_PurchaseOrderLines_QuantityOrdered_Positive", "[QuantityOrdered] > 0");
                t.HasCheckConstraint("CK_PurchaseOrderLines_QuantityReceived_NonNegative", "[QuantityReceived] >= 0");
                t.HasCheckConstraint("CK_PurchaseOrderLines_Received_NotAboveOrdered", "[QuantityReceived] <= [QuantityOrdered]");
                t.HasCheckConstraint("CK_PurchaseOrderLines_UnitCost_NonNegative", "[UnitCost] >= 0");
                t.HasCheckConstraint("CK_PurchaseOrderLines_LineTotal_Consistent", "[LineTotal] = [QuantityOrdered] * [UnitCost]");
            });

            builder.HasKey(x => x.PurchaseOrderLineId);
            builder.Property(x => x.PurchaseOrderLineId).HasColumnName("PurchaseOrderLineId").UseIdentityColumn();

            builder.Property(x => x.CompanyId).HasColumnName("CompanyId").HasColumnType("int").IsRequired();
            builder.Property(x => x.PurchaseOrderId).HasColumnName("PurchaseOrderId").HasColumnType("bigint").IsRequired();
            builder.Property(x => x.LineNumber).HasColumnName("LineNumber").HasColumnType("int").IsRequired();
            builder.Property(x => x.MedicineId).HasColumnName("MedicineId").HasColumnType("int").IsRequired();
            builder.Property(x => x.QuantityOrdered).HasColumnName("QuantityOrdered").HasColumnType("int").IsRequired();
            builder.Property(x => x.QuantityReceived).HasColumnName("QuantityReceived").HasColumnType("int").HasDefaultValue(0).IsRequired();
            builder.Property(x => x.UnitCost).HasColumnName("UnitCost").HasColumnType("decimal(18,2)").HasPrecision(18, 2).IsRequired();
            builder.Property(x => x.LineTotal).HasColumnName("LineTotal").HasColumnType("decimal(18,2)").HasPrecision(18, 2).IsRequired();
            builder.Property(x => x.RowVersion).HasColumnName("RowVersion").HasColumnType("rowversion").IsRowVersion().IsRequired();

            builder.HasAlternateKey(x => new { x.CompanyId, x.PurchaseOrderLineId })
                .HasName("AK_PurchaseOrderLines_CompanyId_PurchaseOrderLineId");

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseOrderLines_Companies_CompanyId");

            builder.HasOne<PurchaseOrder>()
                .WithMany(x => x.Lines)
                .HasForeignKey(x => new { x.CompanyId, x.PurchaseOrderId })
                .HasPrincipalKey(x => new { x.CompanyId, x.PurchaseOrderId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseOrderLines_Orders_CompanyId_PurchaseOrderId");

            builder.HasOne<Medicine>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.MedicineId })
                .HasPrincipalKey(x => new { x.CompanyId, x.MedicineId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseOrderLines_Medicines_CompanyId_MedicineId");

            builder.HasIndex(x => new { x.CompanyId, x.PurchaseOrderId, x.LineNumber })
                .IsUnique()
                .HasDatabaseName("UX_PurchaseOrderLines_Order_LineNumber");

            builder.HasIndex(x => new { x.CompanyId, x.MedicineId })
                .HasDatabaseName("IX_PurchaseOrderLines_Company_Medicine");
        }
    }
}
