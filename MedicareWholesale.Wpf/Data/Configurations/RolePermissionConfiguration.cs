using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
    {
        public void Configure(EntityTypeBuilder<RolePermission> builder)
        {
            builder.ToTable("RolePermissions", "dbo");
            builder.HasKey(x => new { x.RoleId, x.PermissionId });
            builder.Property(x => x.RoleId).HasColumnName("RoleId");
            builder.Property(x => x.PermissionId).HasColumnName("PermissionId");
            builder.HasOne(x => x.Role).WithMany(r => r.RolePermissions).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_RolePermissions_Roles_RoleId");
            builder.HasOne(x => x.Permission).WithMany(p => p.RolePermissions).HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_RolePermissions_Permissions_PermissionId");
            builder.HasIndex(x => x.PermissionId).HasDatabaseName("IX_RolePermissions_PermissionId");

            // Seed baseline permission mappings for non-admin roles (admin is global by role flag).
            var managerPerms = new[] {1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37};
            var cashierPerms = new[] {1,2,5,8,9,10,13,14,16,23,32};
            var storePerms = new[] {1,2,5,6,7,8,11,12,16,23,24,27,28,29,30,31,37};
            var rows = new List<RolePermission>();
            rows.AddRange(managerPerms.Select(pid => new RolePermission { RoleId = 2, PermissionId = pid }));
            rows.AddRange(cashierPerms.Select(pid => new RolePermission { RoleId = 3, PermissionId = pid }));
            rows.AddRange(storePerms.Select(pid => new RolePermission { RoleId = 4, PermissionId = pid }));
            builder.HasData(rows);
        }
    }
}
