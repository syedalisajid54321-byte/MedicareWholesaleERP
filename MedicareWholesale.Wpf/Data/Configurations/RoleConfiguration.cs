using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class RoleConfiguration : IEntityTypeConfiguration<Role>
    {
        public void Configure(EntityTypeBuilder<Role> builder)
        {
            builder.ToTable("Roles", "dbo");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id").UseIdentityColumn();
            builder.Property(x => x.Name).HasColumnName("Name").HasColumnType("nvarchar(100)").HasMaxLength(100).IsRequired();
            builder.Property(x => x.Description).HasColumnName("Description").HasColumnType("nvarchar(300)").HasMaxLength(300).IsRequired(false);
            builder.Property(x => x.IsSystem).HasColumnName("IsSystem").HasColumnType("bit").HasDefaultValue(false).IsRequired();
            builder.Property(x => x.IsGlobalAdmin).HasColumnName("IsGlobalAdmin").HasColumnType("bit").HasDefaultValue(false).IsRequired();
            builder.Property(x => x.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()").IsRequired();
            builder.Property(x => x.UpdatedAt).HasColumnName("UpdatedAt").HasColumnType("datetime2(3)").IsRequired(false);
            builder.HasIndex(x => x.Name).IsUnique().HasDatabaseName("UX_Roles_Name");

            builder.HasData(
                new Role { Id = 1, Name = "Administrator", Description = "Global system administrator", IsSystem = true, IsGlobalAdmin = true, CreatedAt = new DateTime(2026, 12, 6, 0, 0, 0, DateTimeKind.Utc) },
                new Role { Id = 2, Name = "Manager", Description = "Business manager", IsSystem = true, IsGlobalAdmin = false, CreatedAt = new DateTime(2026, 12, 6, 0, 0, 0, DateTimeKind.Utc) },
                new Role { Id = 3, Name = "Cashier", Description = "Sales cashier", IsSystem = true, IsGlobalAdmin = false, CreatedAt = new DateTime(2026, 12, 6, 0, 0, 0, DateTimeKind.Utc) },
                new Role { Id = 4, Name = "Storekeeper", Description = "Inventory storekeeper", IsSystem = true, IsGlobalAdmin = false, CreatedAt = new DateTime(2026, 12, 6, 0, 0, 0, DateTimeKind.Utc) }
            );
        }
    }
}
