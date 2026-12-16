using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
    {
        public void Configure(EntityTypeBuilder<Warehouse> builder)
        {
            builder.ToTable("Warehouses", "dbo", t =>
            {
                t.HasCheckConstraint("CK_Warehouses_Name_NotEmpty", "LEN(LTRIM(RTRIM([Name]))) > 0");
            });

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id").UseIdentityColumn();

            builder.Property(x => x.CompanyId)
                .HasColumnName("CompanyId")
                .HasColumnType("int")
                .IsRequired();

            builder.Property(x => x.Name)
                .HasColumnName("Name")
                .HasColumnType("nvarchar(120)")
                .HasMaxLength(120)
                .IsRequired();

            builder.Property(x => x.NormalizedName)
                .HasColumnName("NormalizedName")
                .HasColumnType("nvarchar(120)")
                .HasMaxLength(120)
                .IsRequired();

            builder.Property(x => x.Code)
                .HasColumnName("Code")
                .HasColumnType("nvarchar(30)")
                .HasMaxLength(30)
                .IsRequired(false);

            builder.Property(x => x.Address)
                .HasColumnName("Address")
                .HasColumnType("nvarchar(300)")
                .HasMaxLength(300)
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

            builder.Property(x => x.RowVersion)
                .HasColumnName("RowVersion")
                .HasColumnType("rowversion")
                .IsRowVersion()
                .IsRequired();

            builder.HasAlternateKey(x => new { x.CompanyId, x.Id })
                .HasName("AK_Warehouses_CompanyId_Id");

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Warehouses_Companies_CompanyId");

            builder.HasIndex(x => new { x.CompanyId, x.NormalizedName })
                .IsUnique()
                .HasDatabaseName("UX_Warehouses_CompanyId_NormalizedName");
        }
    }
}
