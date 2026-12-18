using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MedicareWholesale.Wpf.Data.Configurations
{
    public class PermissionConfiguration : IEntityTypeConfiguration<Permission>
    {
        public void Configure(EntityTypeBuilder<Permission> builder)
        {
            builder.ToTable("Permissions", "dbo");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnName("Id").UseIdentityColumn();
            builder.Property(x => x.Code).HasColumnName("Code").HasColumnType("nvarchar(150)").HasMaxLength(150).IsRequired();
            builder.Property(x => x.Name).HasColumnName("Name").HasColumnType("nvarchar(150)").HasMaxLength(150).IsRequired();
            builder.Property(x => x.Description).HasColumnName("Description").HasColumnType("nvarchar(300)").HasMaxLength(300).IsRequired(false);
            builder.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_Permissions_Code");

            builder.HasData(
                P(1, "dashboard.view", "View Dashboard"),
                P(2, "companies.view", "View Companies"),
                P(3, "companies.create", "Create Companies"),
                P(4, "companies.edit", "Edit Companies"),
                P(5, "medicines.view", "View Medicines"),
                P(6, "medicines.create", "Create Medicines"),
                P(7, "medicines.edit", "Edit Medicines"),
                P(8, "inventory.view", "View Inventory"),
                P(9, "sales.view", "View Sales"),
                P(10, "sales.create", "Create Sales"),
                P(11, "purchases.view", "View Purchases"),
                P(12, "purchases.create", "Create Purchases"),
                P(13, "customers.view", "View Customers"),
                P(14, "customers.create", "Create Customers"),
                P(15, "accounts.view", "View Accounts"),
                P(16, "reports.view", "View Reports"),
                P(17, "users.view", "View Users"),
                P(18, "users.manage", "Manage Users"),
                P(19, "settings.manage", "Manage Settings"),
                P(20, "companies.deactivate", "Activate / Deactivate Companies"),
                P(21, "inventory.manage", "Manage Warehouses, Batches, and Stock"),
                P(22, "categories.manage", "Manage Medicine Categories"),
                P(23, "inventory.transactions.view", "View Inventory Transactions"),
                P(24, "inventory.transactions.post", "Post Inventory Transactions"),
                P(25, "inventory.transactions.adjust", "Adjust Inventory Stock"),
                P(26, "inventory.transactions.reverse", "Reverse Inventory Transactions"),
                P(27, "inventory.reports.view", "View Inventory Reports"),
                // Phase 8. IDs 13/14 already exist: customers.view / customers.create.
                P(28, "suppliers.view", "View Suppliers"),
                P(29, "suppliers.create", "Create Suppliers"),
                P(30, "suppliers.edit", "Edit Suppliers"),
                P(31, "suppliers.deactivate", "Activate / Deactivate Suppliers"),
                P(32, "customers.edit", "Edit Customers"),
                P(33, "customers.deactivate", "Activate / Deactivate Customers"),
                // Phase 9. IDs 11/12 already exist: purchases.view / purchases.create.
                P(34, "purchases.edit", "Edit Purchase Orders"),
                P(35, "purchases.approve", "Approve Purchase Orders"),
                P(36, "purchases.cancel", "Cancel Purchase Orders"),
                P(37, "purchases.receive", "Receive Goods")
            );
        }

        private static Permission P(int id, string code, string name) => new Permission { Id = id, Code = code, Name = name, Description = name };
    }
}
