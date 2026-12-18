using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using MedicareWholesale.Wpf.Models;

namespace MedicareWholesale.Wpf.Data
{
    public class AppDbContext : DbContext
    {
        private const string DefaultConnectionString =
            @"Server=.\SQLEXPRESS;Database=MedicareWholesaleDB;Trusted_Connection=True;TrustServerCertificate=True;";

        public AppDbContext()
        {
        }

        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        // Rehearsal/test override only. When set, the target database name is validated.
        internal const string RehearsalConnectionEnvironmentVariable = "MEDICARE_DB_CONNECTION";
        internal const string AuthorizedRehearsalServerName = @"DESKTOP-M57J4EO\SQLEXPRESS";
        internal const string AuthorizedRehearsalDatabaseName = "MedicareWholesaleDB_Phase3A_Rehearsal";

        public DbSet<Company> Companies { get; set; }
        public DbSet<CompanyAuditLog> CompanyAuditLogs { get; set; }
        public DbSet<Medicine> Medicines { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Warehouse> Warehouses { get; set; }
        public DbSet<Batch> Batches { get; set; }
        public DbSet<InventoryStock> InventoryStocks { get; set; }
        public DbSet<InventoryTransaction> InventoryTransactions { get; set; }
        public DbSet<InventoryTransactionLine> InventoryTransactionLines { get; set; }
        public DbSet<InventoryTransactionCounter> InventoryTransactionCounters { get; set; }
        public DbSet<WholesalerProfile> WholesalerProfiles { get; set; }

        // Phase 8: suppliers are company-scoped; customers are one global account shared across companies.
        public DbSet<Supplier> Suppliers { get; set; }
        public DbSet<SupplierAuditLog> SupplierAuditLogs { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<CustomerAuditLog> CustomerAuditLogs { get; set; }

        // Phase 9: purchasing and goods receiving. All documents are company-scoped.
        public DbSet<PurchaseOrder> PurchaseOrders { get; set; }
        public DbSet<PurchaseOrderLine> PurchaseOrderLines { get; set; }
        public DbSet<GoodsReceipt> GoodsReceipts { get; set; }
        public DbSet<GoodsReceiptLine> GoodsReceiptLines { get; set; }
        public DbSet<PurchaseDocumentCounter> PurchaseDocumentCounters { get; set; }
        public DbSet<PurchaseAuditLog> PurchaseAuditLogs { get; set; }

        // Phase 4B: authentication / authorization
        public DbSet<User> Users { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<UserRole> UserRoles { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<UserCompanyAccess> UserCompanyAccess { get; set; }
        public DbSet<LoginHistory> LoginHistory { get; set; }

        protected override void OnConfiguring(
            DbContextOptionsBuilder optionsBuilder)
        {
            if (optionsBuilder.IsConfigured)
            {
                return;
            }

            optionsBuilder.UseSqlServer(ResolveConnectionString());
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Apply explicit configurations that map to the existing database schema.
            // This keeps EF model metadata aligned with existing tables and avoids
            // convention-driven drift.
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

            base.OnModelCreating(modelBuilder);
        }

        internal static string ResolveConnectionString()
        {
            string? overrideConnectionString = Environment.GetEnvironmentVariable(RehearsalConnectionEnvironmentVariable);

            if (string.IsNullOrWhiteSpace(overrideConnectionString))
            {
                return DefaultConnectionString;
            }

            ValidateRehearsalConnectionString(overrideConnectionString);
            return overrideConnectionString;
        }

        internal static void ValidateRehearsalConnectionString(string connectionString)
        {
            // Safety guard: rehearsal override may only target the explicitly authorized rehearsal database.
            // Do not log or expose the full connection string.
            string databaseName;
            try
            {
                var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString);
                databaseName = builder.InitialCatalog;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "The MEDICARE_DB_CONNECTION override is invalid. Rehearsal testing requires a valid SQL Server connection string.",
                    ex);
            }

            if (!string.Equals(databaseName, AuthorizedRehearsalDatabaseName, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"The MEDICARE_DB_CONNECTION override is not authorized. Rehearsal mode requires database '{AuthorizedRehearsalDatabaseName}'.");
            }
        }
    }

    /// <summary>
    /// Design-time factory used by EF Core tooling for migration scaffolding.
    /// Uses the same provider/configuration pattern as the application context.
    /// </summary>
    public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext(string[] args)
        {
            return new AppDbContext();
        }
    }
}
