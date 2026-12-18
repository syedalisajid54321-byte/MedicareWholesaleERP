using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class CustomerAuditLogConfiguration : IEntityTypeConfiguration<CustomerAuditLog>
    {
        public void Configure(EntityTypeBuilder<CustomerAuditLog> builder)
        {
            builder.ToTable("CustomerAuditLogs", "dbo");

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id").UseIdentityColumn();
            builder.Property(x => x.CustomerId).HasColumnName("CustomerId").HasColumnType("int").IsRequired();
            builder.Property(x => x.Action).HasColumnName("Action").HasColumnType("nvarchar(30)").HasMaxLength(30).IsRequired();
            builder.Property(x => x.OccurredAtUtc).HasColumnName("OccurredAtUtc").HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
            builder.Property(x => x.ChangedByUserId).HasColumnName("ChangedByUserId").HasColumnType("int");
            builder.Property(x => x.ChangedByUsername).HasColumnName("ChangedByUsername").HasColumnType("nvarchar(100)").HasMaxLength(100).IsRequired();
            builder.Property(x => x.Details).HasColumnName("Details").HasColumnType("nvarchar(2000)").HasMaxLength(2000).IsRequired();

            builder.HasOne<Customer>()
                .WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_CustomerAuditLogs_Customers_CustomerId");

            builder.HasIndex(x => new { x.CustomerId, x.OccurredAtUtc })
                .HasDatabaseName("IX_CustomerAuditLogs_CustomerId_OccurredAtUtc");
        }
    }
}
