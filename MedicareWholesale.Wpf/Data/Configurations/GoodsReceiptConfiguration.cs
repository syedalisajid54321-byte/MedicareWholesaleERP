using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
    {
        public void Configure(EntityTypeBuilder<GoodsReceipt> builder)
        {
            builder.ToTable("GoodsReceipts", "dbo", t =>
            {
                t.HasCheckConstraint("CK_GoodsReceipts_Number_NotEmpty", "LEN(LTRIM(RTRIM([ReceiptNumber]))) > 0");
                t.HasCheckConstraint("CK_GoodsReceipts_IdempotencyKey_NotEmpty", "LEN(LTRIM(RTRIM([IdempotencyKey]))) > 0");
                t.HasCheckConstraint("CK_GoodsReceipts_RequestHash_NotEmpty", "LEN(LTRIM(RTRIM([RequestHash]))) > 0");
                t.HasCheckConstraint("CK_GoodsReceipts_Total_NonNegative", "[TotalAmount] >= 0");
            });

            builder.HasKey(x => x.GoodsReceiptId);
            builder.Property(x => x.GoodsReceiptId).HasColumnName("GoodsReceiptId").UseIdentityColumn();

            builder.Property(x => x.CompanyId).HasColumnName("CompanyId").HasColumnType("int").IsRequired();
            builder.Property(x => x.PurchaseOrderId).HasColumnName("PurchaseOrderId").HasColumnType("bigint").IsRequired();
            builder.Property(x => x.SupplierId).HasColumnName("SupplierId").HasColumnType("int").IsRequired();
            builder.Property(x => x.WarehouseId).HasColumnName("WarehouseId").HasColumnType("int").IsRequired();
            builder.Property(x => x.ReceiptNumber).HasColumnName("ReceiptNumber").HasColumnType("nvarchar(60)").HasMaxLength(60).IsRequired();
            builder.Property(x => x.IdempotencyKey).HasColumnName("IdempotencyKey").HasColumnType("nvarchar(150)").HasMaxLength(150).IsRequired();
            builder.Property(x => x.RequestHash).HasColumnName("RequestHash").HasColumnType("nvarchar(64)").HasMaxLength(64).IsRequired();
            builder.Property(x => x.ReceivedDateUtc).HasColumnName("ReceivedDateUtc").HasColumnType("datetime2(3)").IsRequired();
            builder.Property(x => x.Reference).HasColumnName("Reference").HasColumnType("nvarchar(200)").HasMaxLength(200);
            builder.Property(x => x.Notes).HasColumnName("Notes").HasColumnType("nvarchar(1000)").HasMaxLength(1000);
            builder.Property(x => x.TotalAmount).HasColumnName("TotalAmount").HasColumnType("decimal(18,2)").HasPrecision(18, 2).IsRequired();
            builder.Property(x => x.InventoryTransactionId).HasColumnName("InventoryTransactionId").HasColumnType("bigint").IsRequired();
            builder.Property(x => x.CreatedByUserId).HasColumnName("CreatedByUserId").HasColumnType("int");
            builder.Property(x => x.CreatedAtUtc).HasColumnName("CreatedAtUtc").HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
            builder.Property(x => x.RowVersion).HasColumnName("RowVersion").HasColumnType("rowversion").IsRowVersion().IsRequired();

            builder.HasAlternateKey(x => new { x.CompanyId, x.GoodsReceiptId })
                .HasName("AK_GoodsReceipts_CompanyId_GoodsReceiptId");

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_GoodsReceipts_Companies_CompanyId");

            builder.HasOne<PurchaseOrder>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.PurchaseOrderId })
                .HasPrincipalKey(x => new { x.CompanyId, x.PurchaseOrderId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_GoodsReceipts_Orders_CompanyId_PurchaseOrderId");

            builder.HasOne<Supplier>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.SupplierId })
                .HasPrincipalKey(x => new { x.CompanyId, x.SupplierId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_GoodsReceipts_Suppliers_CompanyId_SupplierId");

            builder.HasOne<Warehouse>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.WarehouseId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_GoodsReceipts_Warehouses_CompanyId_WarehouseId");

            builder.HasOne<InventoryTransaction>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.InventoryTransactionId })
                .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_GoodsReceipts_InventoryTransactions_CompanyId_TransactionId");

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_GoodsReceipts_Users_CreatedByUserId");

            builder.HasIndex(x => new { x.CompanyId, x.ReceiptNumber })
                .IsUnique()
                .HasDatabaseName("UX_GoodsReceipts_CompanyId_ReceiptNumber");

            builder.HasIndex(x => new { x.CompanyId, x.IdempotencyKey })
                .IsUnique()
                .HasDatabaseName("UX_GoodsReceipts_CompanyId_IdempotencyKey");

            builder.HasIndex(x => new { x.CompanyId, x.PurchaseOrderId })
                .HasDatabaseName("IX_GoodsReceipts_Company_Order");

            builder.HasIndex(x => new { x.CompanyId, x.SupplierId, x.ReceivedDateUtc })
                .HasDatabaseName("IX_GoodsReceipts_Company_Supplier_Date");

            builder.HasIndex(x => new { x.CompanyId, x.WarehouseId, x.ReceivedDateUtc })
                .HasDatabaseName("IX_GoodsReceipts_Company_Warehouse_Date");
        }
    }
}
