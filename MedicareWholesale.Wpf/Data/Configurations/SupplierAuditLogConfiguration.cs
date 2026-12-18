using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class SupplierAuditLogConfiguration : IEntityTypeConfiguration<SupplierAuditLog>
    {
        public void Configure(EntityTypeBuilder<SupplierAuditLog> builder)
        {
            builder.ToTable("SupplierAuditLogs", "dbo");

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id").UseIdentityColumn();
            builder.Property(x => x.SupplierId).HasColumnName("SupplierId").HasColumnType("int").IsRequired();
            builder.Property(x => x.Action).HasColumnName("Action").HasColumnType("nvarchar(30)").HasMaxLength(30).IsRequired();
            builder.Property(x => x.OccurredAtUtc).HasColumnName("OccurredAtUtc").HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
            builder.Property(x => x.ChangedByUserId).HasColumnName("ChangedByUserId").HasColumnType("int");
            builder.Property(x => x.ChangedByUsername).HasColumnName("ChangedByUsername").HasColumnType("nvarchar(100)").HasMaxLength(100).IsRequired();
            builder.Property(x => x.Details).HasColumnName("Details").HasColumnType("nvarchar(2000)").HasMaxLength(2000).IsRequired();

            builder.HasOne<Supplier>()
                .WithMany()
                .HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_SupplierAuditLogs_Suppliers_SupplierId");

            builder.HasIndex(x => new { x.SupplierId, x.OccurredAtUtc })
                .HasDatabaseName("IX_SupplierAuditLogs_SupplierId_OccurredAtUtc");
        }
    }
}
