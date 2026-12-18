using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
    {
        public void Configure(EntityTypeBuilder<PurchaseOrder> builder)
        {
            builder.ToTable("PurchaseOrders", "dbo", t =>
            {
                t.HasCheckConstraint("CK_PurchaseOrders_Number_NotEmpty", "LEN(LTRIM(RTRIM([OrderNumber]))) > 0");
                t.HasCheckConstraint("CK_PurchaseOrders_Status_Range", "[Status] BETWEEN 0 AND 4");
                t.HasCheckConstraint("CK_PurchaseOrders_Total_NonNegative", "[TotalAmount] >= 0");
                t.HasCheckConstraint("CK_PurchaseOrders_Received_NonNegative", "[ReceivedAmount] >= 0");
                t.HasCheckConstraint("CK_PurchaseOrders_Received_NotAboveTotal", "[ReceivedAmount] <= [TotalAmount]");
                t.HasCheckConstraint(
                    "CK_PurchaseOrders_Approval_Audit",
                    "[Status] IN (0, 4) OR ([ApprovedByUserId] IS NOT NULL AND [ApprovedAtUtc] IS NOT NULL)");
                t.HasCheckConstraint(
                    "CK_PurchaseOrders_Cancel_Audit",
                    "[Status] <> 4 OR ([CancelledByUserId] IS NOT NULL AND [CancelledAtUtc] IS NOT NULL AND LEN(LTRIM(RTRIM([CancellationReason]))) > 0)");
            });

            builder.HasKey(x => x.PurchaseOrderId);
            builder.Property(x => x.PurchaseOrderId).HasColumnName("PurchaseOrderId").UseIdentityColumn();

            builder.Property(x => x.CompanyId).HasColumnName("CompanyId").HasColumnType("int").IsRequired();
            builder.Property(x => x.SupplierId).HasColumnName("SupplierId").HasColumnType("int").IsRequired();
            builder.Property(x => x.OrderNumber).HasColumnName("OrderNumber").HasColumnType("nvarchar(60)").HasMaxLength(60).IsRequired();
            builder.Property(x => x.Status).HasColumnName("Status").HasColumnType("int").IsRequired();
            builder.Property(x => x.OrderDateUtc).HasColumnName("OrderDateUtc").HasColumnType("datetime2(3)").IsRequired();
            builder.Property(x => x.RequiredDateUtc).HasColumnName("RequiredDateUtc").HasColumnType("datetime2(3)");
            builder.Property(x => x.Reference).HasColumnName("Reference").HasColumnType("nvarchar(200)").HasMaxLength(200);
            builder.Property(x => x.Notes).HasColumnName("Notes").HasColumnType("nvarchar(1000)").HasMaxLength(1000);
            builder.Property(x => x.TotalAmount).HasColumnName("TotalAmount").HasColumnType("decimal(18,2)").HasPrecision(18, 2).IsRequired();
            builder.Property(x => x.ReceivedAmount).HasColumnName("ReceivedAmount").HasColumnType("decimal(18,2)").HasPrecision(18, 2).HasDefaultValue(0m).IsRequired();

            builder.Property(x => x.CreatedByUserId).HasColumnName("CreatedByUserId").HasColumnType("int");
            builder.Property(x => x.CreatedAtUtc).HasColumnName("CreatedAtUtc").HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
            builder.Property(x => x.ApprovedByUserId).HasColumnName("ApprovedByUserId").HasColumnType("int");
            builder.Property(x => x.ApprovedAtUtc).HasColumnName("ApprovedAtUtc").HasColumnType("datetime2(3)");
            builder.Property(x => x.CancelledByUserId).HasColumnName("CancelledByUserId").HasColumnType("int");
            builder.Property(x => x.CancelledAtUtc).HasColumnName("CancelledAtUtc").HasColumnType("datetime2(3)");
            builder.Property(x => x.CancellationReason).HasColumnName("CancellationReason").HasColumnType("nvarchar(1000)").HasMaxLength(1000);

            builder.Property(x => x.RowVersion).HasColumnName("RowVersion").HasColumnType("rowversion").IsRowVersion().IsRequired();

            builder.HasAlternateKey(x => new { x.CompanyId, x.PurchaseOrderId })
                .HasName("AK_PurchaseOrders_CompanyId_PurchaseOrderId");

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseOrders_Companies_CompanyId");

            builder.HasOne(x => x.Supplier)
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.SupplierId })
                .HasPrincipalKey(x => new { x.CompanyId, x.SupplierId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseOrders_Suppliers_CompanyId_SupplierId");

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseOrders_Users_CreatedByUserId");

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.ApprovedByUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseOrders_Users_ApprovedByUserId");

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.CancelledByUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseOrders_Users_CancelledByUserId");

            builder.HasIndex(x => new { x.CompanyId, x.OrderNumber })
                .IsUnique()
                .HasDatabaseName("UX_PurchaseOrders_CompanyId_OrderNumber");

            builder.HasIndex(x => new { x.CompanyId, x.Status, x.OrderDateUtc })
                .HasDatabaseName("IX_PurchaseOrders_Company_Status_Date");

            builder.HasIndex(x => new { x.CompanyId, x.SupplierId, x.Status })
                .HasDatabaseName("IX_PurchaseOrders_Company_Supplier_Status");
        }
    }
}
