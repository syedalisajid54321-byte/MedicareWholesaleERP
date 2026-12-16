using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class InventoryTransactionCounterConfiguration : IEntityTypeConfiguration<InventoryTransactionCounter>
    {
        public void Configure(EntityTypeBuilder<InventoryTransactionCounter> builder)
        {
            builder.ToTable("InventoryTransactionCounters", "dbo", t =>
            {
                t.HasCheckConstraint("CK_InventoryTransactionCounters_DateKey_NotEmpty", "LEN(LTRIM(RTRIM([DateKey]))) > 0");
                t.HasCheckConstraint("CK_InventoryTransactionCounters_NextValue_Positive", "[NextValue] > 0");
            });

            builder.HasKey(x => new { x.CompanyId, x.DateKey });

            builder.Property(x => x.CompanyId).HasColumnName("CompanyId").HasColumnType("int").IsRequired();
            builder.Property(x => x.DateKey)
                .HasColumnName("DateKey")
                .HasColumnType("nvarchar(8)")
                .HasMaxLength(8)
                .IsRequired();
            builder.Property(x => x.NextValue).HasColumnName("NextValue").HasColumnType("int").IsRequired();

            builder.Property(x => x.RowVersion)
                .HasColumnName("RowVersion")
                .HasColumnType("rowversion")
                .IsRowVersion()
                .IsRequired();

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryTransactionCounters_Companies_CompanyId");
        }
    }
}
