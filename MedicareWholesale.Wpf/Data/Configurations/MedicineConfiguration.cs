using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    /// <summary>
    /// Maps Medicine to dbo.Medicines. Phase 1 columns keep their verified lengths and
    /// defaults; Phase 6 adds company ownership, category linkage, stock policy,
    /// update timestamp, and rowversion concurrency.
    /// </summary>
    public class MedicineConfiguration : IEntityTypeConfiguration<Medicine>
    {
        public void Configure(EntityTypeBuilder<Medicine> builder)
        {
            builder.ToTable("Medicines", "dbo", t =>
            {
                t.HasCheckConstraint("CK_Medicines_Name_NotEmpty", "LEN(LTRIM(RTRIM([MedicineName]))) > 0");
                t.HasCheckConstraint("CK_Medicines_ReorderLevel_NonNegative", "[ReorderLevel] >= 0");
                t.HasCheckConstraint("CK_Medicines_PurchasePrice_NonNegative", "[PurchasePrice] >= 0");
                t.HasCheckConstraint("CK_Medicines_SellingPrice_NonNegative", "[SellingPrice] >= 0");
            });

            builder.HasKey(m => m.MedicineId);

            builder.Property(m => m.MedicineId)
                .HasColumnName("MedicineId")
                .UseIdentityColumn();

            builder.Property(m => m.CompanyId)
                .HasColumnName("CompanyId")
                .HasColumnType("int")
                .IsRequired();

            builder.Property(m => m.CategoryId)
                .HasColumnName("CategoryId")
                .HasColumnType("int")
                .IsRequired(false);

            builder.Property(m => m.NormalizedMedicineName)
                .HasColumnName("NormalizedMedicineName")
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired();

            builder.Property(m => m.Unit)
                .HasColumnName("Unit")
                .HasColumnType("nvarchar(30)")
                .HasMaxLength(30)
                .IsRequired(false);

            builder.Property(m => m.ReorderLevel)
                .HasColumnName("ReorderLevel")
                .HasColumnType("int")
                .HasDefaultValue(0)
                .IsRequired();

            builder.Property(m => m.MedicineName)
                .HasColumnName("MedicineName")
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired();

            builder.Property(m => m.BrandName)
                .HasColumnName("BrandName")
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired(false);

            builder.Property(m => m.GenericName)
                .HasColumnName("GenericName")
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired(false);

            builder.Property(m => m.Category)
                .HasColumnName("Category")
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100)
                .IsRequired(false);

            builder.Property(m => m.Strength)
                .HasColumnName("Strength")
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100)
                .IsRequired(false);

            builder.Property(m => m.DosageForm)
                .HasColumnName("DosageForm")
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100)
                .IsRequired(false);

            builder.Property(m => m.Barcode)
                .HasColumnName("Barcode")
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100)
                .IsRequired(false);

            builder.Property(m => m.PurchasePrice)
                .HasColumnName("PurchasePrice")
                .HasColumnType("decimal(18,2)")
                .HasPrecision(18, 2)
                .HasDefaultValue(0m)
                .IsRequired();

            builder.Property(m => m.SellingPrice)
                .HasColumnName("SellingPrice")
                .HasColumnType("decimal(18,2)")
                .HasPrecision(18, 2)
                .HasDefaultValue(0m)
                .IsRequired();

            builder.Property(m => m.IsActive)
                .HasColumnName("IsActive")
                .HasColumnType("bit")
                .HasDefaultValue(true)
                .IsRequired();

            builder.Property(m => m.CreatedAt)
                .HasColumnName("CreatedAt")
                .HasColumnType("datetime2")
                .HasDefaultValueSql("(sysdatetime())")
                .IsRequired();

            builder.Property(m => m.UpdatedAt)
                .HasColumnName("UpdatedAt")
                .HasColumnType("datetime2(3)")
                .IsRequired(false);

            builder.Property(m => m.RowVersion)
                .HasColumnName("RowVersion")
                .HasColumnType("rowversion")
                .IsRowVersion()
                .IsRequired();

            builder.HasAlternateKey(m => new { m.CompanyId, m.MedicineId })
                .HasName("AK_Medicines_CompanyId_MedicineId");

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(m => m.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Medicines_Companies_CompanyId");

            builder.HasOne<Category>()
                .WithMany()
                .HasForeignKey(m => new { m.CompanyId, m.CategoryId })
                .HasPrincipalKey(c => new { c.CompanyId, c.Id })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Medicines_Categories_CompanyId_CategoryId");

            // Duplicate medicine names are prevented per company, not globally.
            builder.HasIndex(m => new { m.CompanyId, m.NormalizedMedicineName })
                .IsUnique()
                .HasDatabaseName("UX_Medicines_CompanyId_NormalizedMedicineName");

            builder.HasIndex(m => new { m.CompanyId, m.CategoryId })
                .HasDatabaseName("IX_Medicines_CompanyId_CategoryId");
        }
    }
}
