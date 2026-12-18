using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    /// <summary>
    /// Company-scoped supplier master. Duplicate names are unique per company after
    /// trim + invariant uppercase normalization.
    /// </summary>
    public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
    {
        public void Configure(EntityTypeBuilder<Supplier> builder)
        {
            builder.ToTable("Suppliers", "dbo", t =>
            {
                t.HasCheckConstraint("CK_Suppliers_Name_NotEmpty", "LEN(LTRIM(RTRIM([Name]))) > 0");
                t.HasCheckConstraint("CK_Suppliers_OpeningBalance_NonNegative", "[OpeningBalance] >= 0");
                t.HasCheckConstraint("CK_Suppliers_TransactionBalance_NonNegative", "[TransactionBalance] >= 0");
                t.HasCheckConstraint("CK_Suppliers_CurrentBalance_Consistent",
                    "[CurrentBalance] = [OpeningBalance] + [TransactionBalance]");
            });

            builder.HasKey(x => x.SupplierId);
            builder.Property(x => x.SupplierId).HasColumnName("SupplierId").UseIdentityColumn();

            builder.Property(x => x.CompanyId).HasColumnName("CompanyId").HasColumnType("int").IsRequired();
            builder.Property(x => x.Name).HasColumnName("Name").HasColumnType("nvarchar(200)").HasMaxLength(200).IsRequired();
            builder.Property(x => x.NormalizedName).HasColumnName("NormalizedName").HasColumnType("nvarchar(200)").HasMaxLength(200).IsRequired();
            builder.Property(x => x.ContactPerson).HasColumnName("ContactPerson").HasColumnType("nvarchar(150)").HasMaxLength(150);
            builder.Property(x => x.Phone).HasColumnName("Phone").HasColumnType("nvarchar(30)").HasMaxLength(30);
            builder.Property(x => x.AlternativePhone).HasColumnName("AlternativePhone").HasColumnType("nvarchar(30)").HasMaxLength(30);
            builder.Property(x => x.Email).HasColumnName("Email").HasColumnType("nvarchar(150)").HasMaxLength(150);
            builder.Property(x => x.Address).HasColumnName("Address").HasColumnType("nvarchar(300)").HasMaxLength(300);
            builder.Property(x => x.City).HasColumnName("City").HasColumnType("nvarchar(100)").HasMaxLength(100);
            builder.Property(x => x.Country).HasColumnName("Country").HasColumnType("nvarchar(100)").HasMaxLength(100);
            builder.Property(x => x.Notes).HasColumnName("Notes").HasColumnType("nvarchar(1000)").HasMaxLength(1000);

            builder.Property(x => x.OpeningBalance).HasColumnName("OpeningBalance").HasColumnType("decimal(18,2)").HasDefaultValue(0m).IsRequired();
            builder.Property(x => x.TransactionBalance).HasColumnName("TransactionBalance").HasColumnType("decimal(18,2)").HasDefaultValue(0m).IsRequired();
            builder.Property(x => x.CurrentBalance).HasColumnName("CurrentBalance").HasColumnType("decimal(18,2)").HasDefaultValue(0m).IsRequired();

            builder.Property(x => x.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValue(true).IsRequired();
            builder.Property(x => x.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
            builder.Property(x => x.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime2(3)");
            builder.Property(x => x.RowVersion).HasColumnName("RowVersion").HasColumnType("rowversion").IsRowVersion().IsRequired();

            builder.HasAlternateKey(x => new { x.CompanyId, x.SupplierId })
                .HasName("AK_Suppliers_CompanyId_SupplierId");

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Suppliers_Companies_CompanyId");

            builder.HasIndex(x => x.CompanyId).HasDatabaseName("IX_Suppliers_CompanyId");
            builder.HasIndex(x => x.Name).HasDatabaseName("IX_Suppliers_Name");
            builder.HasIndex(x => new { x.CompanyId, x.NormalizedName })
                .IsUnique()
                .HasDatabaseName("UX_Suppliers_CompanyId_NormalizedName");
        }
    }
}
