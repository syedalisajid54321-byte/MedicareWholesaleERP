using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class InventoryStockConfiguration : IEntityTypeConfiguration<InventoryStock>
    {
        public void Configure(EntityTypeBuilder<InventoryStock> builder)
        {
            builder.ToTable("InventoryStocks", "dbo", t =>
            {
                t.HasCheckConstraint("CK_InventoryStocks_Quantity_NonNegative", "[Quantity] >= 0");
                t.HasCheckConstraint("CK_InventoryStocks_Reserved_NonNegative", "[ReservedQuantity] >= 0");
                t.HasCheckConstraint(
                    "CK_InventoryStocks_Reserved_NotAboveQuantity",
                    "[ReservedQuantity] <= [Quantity]");
            });

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id").UseIdentityColumn();

            builder.Property(x => x.CompanyId)
                .HasColumnName("CompanyId")
                .HasColumnType("int")
                .IsRequired();

            builder.Property(x => x.WarehouseId)
                .HasColumnName("WarehouseId")
                .HasColumnType("int")
                .IsRequired();

            builder.Property(x => x.BatchId)
                .HasColumnName("BatchId")
                .HasColumnType("int")
                .IsRequired();

            builder.Property(x => x.Quantity)
                .HasColumnName("Quantity")
                .HasColumnType("int")
                .HasDefaultValue(0)
                .IsRequired();

            builder.Property(x => x.ReservedQuantity)
                .HasColumnName("ReservedQuantity")
                .HasColumnType("int")
                .HasDefaultValue(0)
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

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryStocks_Companies_CompanyId");

            builder.HasOne<Warehouse>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.WarehouseId })
                .HasPrincipalKey(w => new { w.CompanyId, w.Id })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryStocks_Warehouses_CompanyId_WarehouseId");

            builder.HasOne<Batch>()
                .WithMany()
                .HasForeignKey(x => new { x.CompanyId, x.BatchId })
                .HasPrincipalKey(b => new { b.CompanyId, b.Id })
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_InventoryStocks_Batches_CompanyId_BatchId");

            builder.HasIndex(x => new { x.CompanyId, x.WarehouseId, x.BatchId })
                .IsUnique()
                .HasDatabaseName("UX_InventoryStocks_CompanyId_WarehouseId_BatchId");

            builder.HasIndex(x => x.BatchId)
                .HasDatabaseName("IX_InventoryStocks_BatchId");
        }
    }
}
