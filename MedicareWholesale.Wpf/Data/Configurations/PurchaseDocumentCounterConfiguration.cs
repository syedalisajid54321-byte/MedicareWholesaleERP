using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class PurchaseDocumentCounterConfiguration : IEntityTypeConfiguration<PurchaseDocumentCounter>
    {
        public void Configure(EntityTypeBuilder<PurchaseDocumentCounter> builder)
        {
            builder.ToTable("PurchaseDocumentCounters", "dbo", t =>
            {
                t.HasCheckConstraint("CK_PurchaseDocumentCounters_Type_Range", "[DocumentType] BETWEEN 0 AND 1");
                t.HasCheckConstraint("CK_PurchaseDocumentCounters_DateKey_NotEmpty", "LEN(LTRIM(RTRIM([DateKey]))) = 8");
                t.HasCheckConstraint("CK_PurchaseDocumentCounters_NextValue_Positive", "[NextValue] > 0");
            });

            builder.HasKey(x => new { x.CompanyId, x.DocumentType, x.DateKey });

            builder.Property(x => x.CompanyId).HasColumnName("CompanyId").HasColumnType("int").IsRequired();
            builder.Property(x => x.DocumentType).HasColumnName("DocumentType").HasColumnType("int").IsRequired();
            builder.Property(x => x.DateKey).HasColumnName("DateKey").HasColumnType("nvarchar(8)").HasMaxLength(8).IsRequired();
            builder.Property(x => x.NextValue).HasColumnName("NextValue").HasColumnType("int").IsRequired();
            builder.Property(x => x.RowVersion).HasColumnName("RowVersion").HasColumnType("rowversion").IsRowVersion().IsRequired();

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_PurchaseDocumentCounters_Companies_CompanyId");
        }
    }
}
