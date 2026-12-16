using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class BatchConfiguration : IEntityTypeConfiguration<Batch>
    {
        public void Configure(EntityTypeBuilder<Batch> builder)
        {
            builder.ToTable("Batches", "dbo", t =>
            {
                t.HasCheckConstraint("CK_Batches_PurchasePrice_NonNegative", "[PurchasePrice] >= 0");
                t.HasCheckConstraint(
                    "CK_Batches_ExpiryDate_NotBeforeManufacturing",
                    "[ManufacturingDate] IS NULL OR [ExpiryDate] >= [ManufacturingDate]");
            });

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id").UseIdentityColumn();

            builder.Property(x => x.CompanyId)
                .HasColumnName("CompanyId")
                .HasColumnType("int")
                .IsRequired();

            builder.Property(x => x.MedicineId)
                .HasColumnName("MedicineId")
                .HasColumnType("int")
                .IsRequired();

            builder.Property(x => x.BatchNumber)
                .HasColumnName("BatchNumber")
                .HasColumnType("nvarchar(60)")
                .HasMaxLength(60)
                .IsRequired();

            builder.Property(x => x.NormalizedBatchNumber)
                .HasColumnName("NormalizedBatchNumber")
                .HasColumnType("nvarchar(60)")
                .HasMaxLength(60)
                .IsRequired();

            builder.Property(x => x.ManufacturingDate)
                .HasColumnName("ManufacturingDate")
                .HasColumnType("date")
                .IsRequired(false);

            builder.Property(x => x.ExpiryDate)
                .HasColumnName("ExpiryDate")
                .HasColumnType("date")
                .IsRequired();

            builder.Property(x => x.PurchasePrice)
                .HasColumnName("PurchasePrice")
                .HasColumnType("decimal(18,2)")
                .HasPrecision(18, 2)
                .HasDefaultValue(0m)
                .IsRequired();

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
                .HasName("AK_Batches_CompanyId_Id");

            builder.HasAlternateKey(x => new { x.CompanyId, x.MedicineId, x.Id })
                .HasName("AK_Batches_CompanyId_MedicineId_Id");

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Batches_Companies_CompanyId");

            builder.HasOne<Medicine>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.MedicineId })
                .HasPrincipalKey(m => new { m.CompanyId, m.MedicineId })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Batches_Medicines_CompanyId_MedicineId");

            builder.HasIndex(x => new { x.CompanyId, x.MedicineId, x.NormalizedBatchNumber })
                .IsUnique()
                .HasDatabaseName("UX_Batches_CompanyId_MedicineId_NormalizedBatchNumber");

            builder.HasIndex(x => new { x.CompanyId, x.ExpiryDate })
                .HasDatabaseName("IX_Batches_CompanyId_ExpiryDate");
        }
    }
}
