using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Tests
{
    /// <summary>
    /// SQLite-backed isolated test context. It deliberately uses a minimal model instead of
    /// the SQL Server production configuration so no test can open a production database.
    /// Row-version columns are generated with randomblob(8) to preserve posting-engine
    /// concurrency-token behaviour without requiring SQL Server.
    /// </summary>
    public sealed class TestAppDbContext : AppDbContext
    {
        public TestAppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Do not call base: the production model contains SQL Server-specific
            // constraints, defaults and rowversion mappings.
            modelBuilder.Ignore<Category>();
            modelBuilder.Ignore<CompanyAuditLog>();
            modelBuilder.Ignore<LoginHistory>();
            modelBuilder.Ignore<Permission>();
            modelBuilder.Ignore<Role>();
            modelBuilder.Ignore<RolePermission>();
            modelBuilder.Ignore<UserRole>();
            modelBuilder.Ignore<WholesalerProfile>();

            modelBuilder.Entity<Company>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Id).ValueGeneratedOnAdd();
                entity.Property(x => x.CompanyName).IsRequired();
                entity.Ignore(x => x.RowVersion);
            });

            modelBuilder.Entity<User>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Id).ValueGeneratedOnAdd();
                entity.Property(x => x.Username).IsRequired();
                entity.Ignore(x => x.UserRoles);
            });

            modelBuilder.Entity<UserCompanyAccess>(entity =>
            {
                entity.HasKey(x => new { x.UserId, x.CompanyId });
                entity.HasOne(x => x.User)
                    .WithMany(x => x.CompanyAccesses)
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.Company)
                    .WithMany()
                    .HasForeignKey(x => x.CompanyId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Medicine>(entity =>
            {
                entity.HasKey(x => x.MedicineId);
                entity.Property(x => x.MedicineId).ValueGeneratedOnAdd();
                entity.HasAlternateKey(x => new { x.CompanyId, x.MedicineId });
                entity.Property(x => x.MedicineName).IsRequired();
            });

            modelBuilder.Entity<Warehouse>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Id).ValueGeneratedOnAdd();
                entity.HasAlternateKey(x => new { x.CompanyId, x.Id });
                entity.Property(x => x.Name).IsRequired();
            });

            modelBuilder.Entity<Batch>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Id).ValueGeneratedOnAdd();
                entity.HasAlternateKey(x => new { x.CompanyId, x.Id });
                entity.HasAlternateKey(x => new { x.CompanyId, x.MedicineId, x.Id });
                entity.Property(x => x.BatchNumber).IsRequired();
                entity.HasOne<Medicine>()
                    .WithMany()
                    .HasForeignKey(x => new { x.CompanyId, x.MedicineId })
                    .HasPrincipalKey(x => new { x.CompanyId, x.MedicineId })
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<InventoryStock>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Id).ValueGeneratedOnAdd();
                ConfigureRowVersion(entity.Property(x => x.RowVersion));
                entity.HasIndex(x => new { x.CompanyId, x.WarehouseId, x.BatchId }).IsUnique();
                entity.HasOne<Warehouse>()
                    .WithMany()
                    .HasForeignKey(x => new { x.CompanyId, x.WarehouseId })
                    .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<Batch>()
                    .WithMany()
                    .HasForeignKey(x => new { x.CompanyId, x.BatchId })
                    .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<InventoryTransaction>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Id).ValueGeneratedOnAdd();
                ConfigureRowVersion(entity.Property(x => x.RowVersion));
                entity.HasAlternateKey(x => new { x.CompanyId, x.Id });
                entity.HasIndex(x => new { x.CompanyId, x.TransactionNumber }).IsUnique();
                entity.HasIndex(x => new { x.ReversalOfCompanyId, x.ReversalOfTransactionId })
                    .IsUnique()
                    .HasFilter("[ReversalOfTransactionId] IS NOT NULL");
                entity.HasOne<InventoryTransaction>()
                    .WithMany()
                    .HasForeignKey(x => new { x.ReversalOfCompanyId, x.ReversalOfTransactionId })
                    .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<InventoryTransactionLine>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Id).ValueGeneratedOnAdd();
                ConfigureRowVersion(entity.Property(x => x.RowVersion));
                entity.HasIndex(x => new { x.CompanyId, x.TransactionId, x.LineNumber }).IsUnique();
                entity.HasOne(x => x.Transaction)
                    .WithMany(x => x.Lines)
                    .HasForeignKey(x => new { x.CompanyId, x.TransactionId })
                    .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<Warehouse>()
                    .WithMany()
                    .HasForeignKey(x => new { x.CompanyId, x.WarehouseId })
                    .HasPrincipalKey(x => new { x.CompanyId, x.Id })
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<Medicine>()
                    .WithMany()
                    .HasForeignKey(x => new { x.CompanyId, x.MedicineId })
                    .HasPrincipalKey(x => new { x.CompanyId, x.MedicineId })
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<Batch>()
                    .WithMany()
                    .HasForeignKey(x => new { x.CompanyId, x.MedicineId, x.BatchId })
                    .HasPrincipalKey(x => new { x.CompanyId, x.MedicineId, x.Id })
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<InventoryTransactionCounter>(entity =>
            {
                entity.HasKey(x => new { x.CompanyId, x.DateKey });
                ConfigureRowVersion(entity.Property(x => x.RowVersion));
            });
        }

        private static void ConfigureRowVersion(
            Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<byte[]?> property)
            => property.HasColumnType("BLOB")
                .HasDefaultValueSql("(randomblob(8))")
                .ValueGeneratedOnAdd()
                .IsRequired();
    }
}
