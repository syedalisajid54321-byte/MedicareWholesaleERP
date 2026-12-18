using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    /// <summary>
    /// Global customer master. One account is shared across companies; the unique key is
    /// therefore on the normalized name only, not on company + name.
    /// </summary>
    public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
    {
        public void Configure(EntityTypeBuilder<Customer> builder)
        {
            builder.ToTable("Customers", "dbo", t =>
            {
                t.HasCheckConstraint("CK_Customers_Name_NotEmpty", "LEN(LTRIM(RTRIM([Name]))) > 0");
                t.HasCheckConstraint("CK_Customers_OpeningBalance_NonNegative", "[OpeningBalance] >= 0");
                t.HasCheckConstraint("CK_Customers_TransactionBalance_NonNegative", "[TransactionBalance] >= 0");
                t.HasCheckConstraint("CK_Customers_CurrentBalance_Consistent",
                    "[CurrentBalance] = [OpeningBalance] + [TransactionBalance]");
                t.HasCheckConstraint("CK_Customers_CreditLimit_NonNegative", "[CreditLimit] >= 0");
            });

            builder.HasKey(x => x.CustomerId);
            builder.Property(x => x.CustomerId).HasColumnName("CustomerId").UseIdentityColumn();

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
            builder.Property(x => x.CreditLimit).HasColumnName("CreditLimit").HasColumnType("decimal(18,2)").HasDefaultValue(0m).IsRequired();

            builder.Property(x => x.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValue(true).IsRequired();
            builder.Property(x => x.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
            builder.Property(x => x.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime2(3)");
            builder.Property(x => x.RowVersion).HasColumnName("RowVersion").HasColumnType("rowversion").IsRowVersion().IsRequired();

            builder.HasIndex(x => x.Name).HasDatabaseName("IX_Customers_Name");
            builder.HasIndex(x => x.NormalizedName)
                .IsUnique()
                .HasDatabaseName("UX_Customers_NormalizedName");
        }
    }
}
