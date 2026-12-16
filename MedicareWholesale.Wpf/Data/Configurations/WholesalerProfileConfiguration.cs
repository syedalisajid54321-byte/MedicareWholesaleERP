using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    /// <summary>
    /// Maps WholesalerProfile to dbo.WholesalerProfiles as the single installation profile.
    /// </summary>
    public class WholesalerProfileConfiguration : IEntityTypeConfiguration<WholesalerProfile>
    {
        public void Configure(EntityTypeBuilder<WholesalerProfile> builder)
        {
            builder.ToTable("WholesalerProfiles", "dbo", t =>
            {
                t.HasCheckConstraint("CK_WholesalerProfiles_Singleton", "[Id] = 1");
            });

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .HasColumnName("Id")
                .HasColumnType("int")
                .ValueGeneratedNever();

            builder.Property(x => x.WholesalerName)
                .HasColumnName("WholesalerName")
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired();

            builder.Property(x => x.OwnerName)
                .HasColumnName("OwnerName")
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired(false);

            builder.Property(x => x.LogoPath)
                .HasColumnName("LogoPath")
                .HasColumnType("nvarchar(500)")
                .HasMaxLength(500)
                .IsRequired(false);

            builder.Property(x => x.Phone)
                .HasColumnName("Phone")
                .HasColumnType("nvarchar(30)")
                .HasMaxLength(30)
                .IsRequired(false);

            builder.Property(x => x.WhatsApp)
                .HasColumnName("WhatsApp")
                .HasColumnType("nvarchar(30)")
                .HasMaxLength(30)
                .IsRequired(false);

            builder.Property(x => x.Email)
                .HasColumnName("Email")
                .HasColumnType("nvarchar(150)")
                .HasMaxLength(150)
                .IsRequired(false);

            builder.Property(x => x.Address)
                .HasColumnName("Address")
                .HasColumnType("nvarchar(300)")
                .HasMaxLength(300)
                .IsRequired(false);

            builder.Property(x => x.City)
                .HasColumnName("City")
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100)
                .IsRequired(false);

            builder.Property(x => x.Country)
                .HasColumnName("Country")
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100)
                .IsRequired(false);

            builder.Property(x => x.BusinessLicense)
                .HasColumnName("BusinessLicense")
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100)
                .IsRequired(false);

            builder.Property(x => x.TaxNumber)
                .HasColumnName("TaxNumber")
                .HasColumnType("nvarchar(100)")
                .HasMaxLength(100)
                .IsRequired(false);

            builder.Property(x => x.DefaultCurrency)
                .HasColumnName("DefaultCurrency")
                .HasColumnType("char(3)")
                .HasMaxLength(3)
                .IsFixedLength()
                .HasDefaultValue("AFN")
                .IsRequired();

            builder.Property(x => x.InvoiceFooter)
                .HasColumnName("InvoiceFooter")
                .HasColumnType("nvarchar(1000)")
                .HasMaxLength(1000)
                .IsRequired(false);

            builder.Property(x => x.AuthorizedSignaturePath)
                .HasColumnName("AuthorizedSignaturePath")
                .HasColumnType("nvarchar(500)")
                .HasMaxLength(500)
                .IsRequired(false);

            builder.Property(x => x.Website)
                .HasColumnName("Website")
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired(false);

            builder.Property(x => x.IsActive)
                .HasColumnName("IsActive")
                .HasColumnType("bit")
                .HasDefaultValue(true)
                .IsRequired();

            builder.Property(x => x.CreatedAt)
                .HasColumnName("CreatedAt")
                .HasColumnType("datetime2(3)")
                .HasDefaultValueSql("SYSUTCDATETIME()")
                .IsRequired();

            builder.Property(x => x.UpdatedAt)
                .HasColumnName("UpdatedAt")
                .HasColumnType("datetime2(3)")
                .IsRequired(false);
        }
    }
}
