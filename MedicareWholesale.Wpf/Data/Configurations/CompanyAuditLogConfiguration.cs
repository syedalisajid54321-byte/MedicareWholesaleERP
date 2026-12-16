using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class CompanyAuditLogConfiguration : IEntityTypeConfiguration<CompanyAuditLog>
    {
        public void Configure(EntityTypeBuilder<CompanyAuditLog> builder)
        {
            builder.ToTable("CompanyAuditLogs", "dbo");

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id)
                .HasColumnName("Id")
                .UseIdentityColumn();

            builder.Property(x => x.CompanyId)
                .HasColumnName("CompanyId")
                .HasColumnType("int")
                .IsRequired();

            builder.Property(x => x.Action)
                .HasColumnName("Action")
                .HasColumnType("nvarchar(30)")
                .HasMaxLength(30)
                .IsRequired();

            builder.Property(x => x.OccurredAtUtc)
                .HasColumnName("OccurredAtUtc")
                .HasColumnType("datetime2(3)")
                .HasDefaultValueSql("SYSUTCDATETIME()")
                .IsRequired();

            builder.Property(x => x.ChangedByUserId)
                .HasColumnName("ChangedByUserId")
                .HasColumnType("int")
                .IsRequired(false);

            builder.Property(x => x.ChangedByUsername)
                .HasColumnName("ChangedByUsername")
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100)
                .IsRequired();

            builder.Property(x => x.Details)
                .HasColumnName("Details")
                .HasColumnType("nvarchar(2000)")
                .HasMaxLength(2000)
                .IsRequired();

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_CompanyAuditLogs_Companies_CompanyId");

            builder.HasIndex(x => new { x.CompanyId, x.OccurredAtUtc })
                .HasDatabaseName("IX_CompanyAuditLogs_CompanyId_OccurredAtUtc");
        }
    }
}
