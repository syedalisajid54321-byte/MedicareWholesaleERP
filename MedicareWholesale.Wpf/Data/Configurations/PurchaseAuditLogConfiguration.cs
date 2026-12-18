using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class PurchaseAuditLogConfiguration : IEntityTypeConfiguration<PurchaseAuditLog>
    {
        public void Configure(EntityTypeBuilder<PurchaseAuditLog> builder)
        {
            builder.ToTable("PurchaseAuditLogs", "dbo", t =>
            {
                t.HasCheckConstraint("CK_PurchaseAuditLogs_Action_NotEmpty", "LEN(LTRIM(RTRIM([Action]))) > 0");
                t.HasCheckConstraint("CK_PurchaseAuditLogs_User_NotEmpty", "LEN(LTRIM(RTRIM([ChangedByUsername]))) > 0");
                t.HasCheckConstraint("CK_PurchaseAuditLogs_Details_NotEmpty", "LEN(LTRIM(RTRIM([Details]))) > 0");
                t.HasCheckConstraint(
                    "CK_PurchaseAuditLogs_Document_Required",
                    "[PurchaseOrderId] IS NOT NULL OR [GoodsReceiptId] IS NOT NULL");
            });

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id").UseIdentityColumn();

            builder.Property(x => x.CompanyId).HasColumnName("CompanyId").HasColumnType("int").IsRequired();
            builder.Property(x => x.PurchaseOrderId).HasColumnName("PurchaseOrderId").HasColumnType("bigint");
            builder.Property(x => x.GoodsReceiptId).HasColumnName("GoodsReceiptId").HasColumnType("bigint");
            builder.Property(x => x.Action).HasColumnName("Action").HasColumnType("nvarchar(80)").HasMaxLength(80).IsRequired();
            builder.Property(x => x.OccurredAtUtc).HasColumnName("OccurredAtUtc").HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
            builder.Property(x => x.ChangedByUserId).HasColumnName("ChangedByUserId").HasColumnType("int");
            builder.Property(x => x.ChangedByUsername).HasColumnName("ChangedByUsername").HasColumnType("nvarchar(150)").HasMaxLength(150).IsRequired();
            builder.Property(x => x.Details).HasColumnName("Details").HasColumnType("nvarchar(2000)").HasMaxLength(2000).IsRequired();

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseAuditLogs_Companies_CompanyId");

            builder.HasOne<PurchaseOrder>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.PurchaseOrderId })
                .HasPrincipalKey(x => new { x.CompanyId, x.PurchaseOrderId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseAuditLogs_Orders_CompanyId_PurchaseOrderId");

            builder.HasOne<GoodsReceipt>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.GoodsReceiptId })
                .HasPrincipalKey(x => new { x.CompanyId, x.GoodsReceiptId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseAuditLogs_Receipts_CompanyId_GoodsReceiptId");

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.ChangedByUserId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseAuditLogs_Users_ChangedByUserId");

            builder.HasIndex(x => new { x.CompanyId, x.OccurredAtUtc })
                .HasDatabaseName("IX_PurchaseAuditLogs_Company_Date");

            builder.HasIndex(x => new { x.PurchaseOrderId, x.OccurredAtUtc })
                .HasDatabaseName("IX_PurchaseAuditLogs_Order_Date");

            builder.HasIndex(x => new { x.GoodsReceiptId, x.OccurredAtUtc })
                .HasDatabaseName("IX_PurchaseAuditLogs_Receipt_Date");
        }
    }
}
