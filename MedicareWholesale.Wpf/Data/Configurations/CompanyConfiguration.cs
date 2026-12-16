using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    /// <summary>
    /// Maps Company to the existing dbo.Companies table.
    /// Existing columns and the Phase 3C WholesalerProfileId relationship remain unchanged.
    /// Phase 5 Stage A adds model-only mappings for normalized name, update timestamp, and rowversion.
    /// The corresponding migration is not created or applied in this step.
    /// </summary>
    public class CompanyConfiguration : IEntityTypeConfiguration<Company>
    {
        public void Configure(EntityTypeBuilder<Company> builder)
        {
            builder.ToTable("Companies", "dbo", t =>
            {
                t.HasCheckConstraint("CK_Companies_CompanyName_NotEmpty", "LEN(LTRIM(RTRIM([CompanyName]))) > 0");
                t.HasCheckConstraint("CK_Companies_Currency", "[Currency] IN (N'AFN', N'USD')");
            });

            builder.HasKey(c => c.Id);

            builder.Property(c => c.Id)
                .HasColumnName("Id")
                .UseIdentityColumn();

            builder.Property(c => c.WholesalerProfileId)
                .HasColumnName("WholesalerProfileId")
                .HasColumnType("int")
                .HasDefaultValue(1)
                .IsRequired();

            // Existing business columns intentionally stay nvarchar(max): changing their widths
            // would rewrite the Companies table and is outside this migration's approved scope.
            // CompanyService enforces the application-level length limits on every write.
            builder.Property(c => c.CompanyName)
                .HasColumnName("CompanyName")
                .HasColumnType("nvarchar(max)")
                .IsRequired();

            builder.Property(c => c.NormalizedCompanyName)
                .HasColumnName("NormalizedCompanyName")
                .HasColumnType("nvarchar(200)")
                .HasMaxLength(200)
                .IsRequired();

            builder.Property(c => c.OwnerName)
                .HasColumnName("OwnerName")
                .HasColumnType("nvarchar(max)")
                .IsRequired();

            builder.Property(c => c.Phone)
                .HasColumnName("Phone")
                .HasColumnType("nvarchar(max)")
                .IsRequired();

            builder.Property(c => c.Address)
                .HasColumnName("Address")
                .HasColumnType("nvarchar(max)")
                .IsRequired();

            builder.Property(c => c.Email)
                .HasColumnName("Email")
                .HasColumnType("nvarchar(max)")
                .IsRequired();

            builder.Property(c => c.LicenseNumber)
                .HasColumnName("LicenseNumber")
                .HasColumnType("nvarchar(max)")
                .IsRequired();

            builder.Property(c => c.Currency)
                .HasColumnName("Currency")
                .HasColumnType("nvarchar(max)")
                .IsRequired();

            builder.Property(c => c.IsActive)
                .HasColumnName("IsActive")
                .HasColumnType("bit")
                .IsRequired();

            builder.Property(c => c.CreatedAt)
                .HasColumnName("CreatedAt")
                .HasColumnType("datetime2")
                .IsRequired();

            builder.Property(c => c.UpdatedAt)
                .HasColumnName("UpdatedAt")
                .HasColumnType("datetime2(3)");

            builder.Property(c => c.RowVersion)
                .HasColumnName("RowVersion")
                .HasColumnType("rowversion")
                .IsRowVersion();

            builder.HasIndex(c => c.WholesalerProfileId)
                .HasDatabaseName("IX_Companies_WholesalerProfileId");

            // Database-level duplicate guarantee. CompanyService also performs a friendly
            // pre-check; this unique index closes the concurrent-create race.
            builder.HasIndex(c => new { c.WholesalerProfileId, c.NormalizedCompanyName })
                .IsUnique()
                .HasDatabaseName("UX_Companies_WholesalerProfileId_NormalizedCompanyName");

            builder.HasOne<WholesalerProfile>()
                .WithMany()
                .HasForeignKey(c => c.WholesalerProfileId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Companies_WholesalerProfiles_WholesalerProfileId");
        }
    }
}
