using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Tests
{
    public sealed class InventoryTestHarness : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly DbContextOptions<AppDbContext> _options;

        public static readonly string[] AllPermissions =
        {
            "inventory.view",
            "inventory.manage",
            "categories.manage",
            "inventory.transactions.view",
            "inventory.transactions.post",
            "inventory.transactions.adjust",
            "inventory.transactions.reverse",
            "inventory.reports.view"
        };

        public InventoryTestHarness()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            _options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(_connection)
                .Options;

            using var db = new TestAppDbContext(_options);
            db.Database.EnsureCreated();

            db.Companies.AddRange(
                new Company
                {
                    Id = 1,
                    CompanyName = "Test Company",
                    NormalizedCompanyName = "TEST COMPANY",
                    Currency = "AFN",
                    IsActive = true
                },
                new Company
                {
                    Id = 2,
                    CompanyName = "Other Company",
                    NormalizedCompanyName = "OTHER COMPANY",
                    Currency = "AFN",
                    IsActive = true
                });

            db.Users.Add(new User
            {
                Id = 1,
                Username = "phase7tester",
                NormalizedUsername = "PHASE7TESTER",
                DisplayName = "Phase 7 Tester",
                PasswordHash = "not-used",
                CreatedAt = DateTime.UtcNow
            });

            db.UserCompanyAccess.Add(new UserCompanyAccess
            {
                UserId = 1,
                CompanyId = 1,
                CanView = true,
                CanCreate = true,
                CanEdit = true,
                CanDelete = false,
                CreatedAt = DateTime.UtcNow
            });

            db.Medicines.Add(new Medicine
            {
                MedicineId = 1,
                CompanyId = 1,
                MedicineName = "Test Medicine",
                NormalizedMedicineName = "TEST MEDICINE",
                BrandName = "Test Brand",
                GenericName = "Test Generic",
                Category = "Tablet",
                Strength = "10 mg",
                DosageForm = "Tablet",
                Barcode = "TEST-001",
                Unit = "box",
                ReorderLevel = 0,
                PurchasePrice = 5.50m,
                SellingPrice = 8.00m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });

            db.Warehouses.AddRange(
                new Warehouse
                {
                    Id = 1,
                    CompanyId = 1,
                    Name = "Main Warehouse",
                    NormalizedName = "MAIN WAREHOUSE",
                    Code = "MAIN",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                },
                new Warehouse
                {
                    Id = 2,
                    CompanyId = 1,
                    Name = "Secondary Warehouse",
                    NormalizedName = "SECONDARY WAREHOUSE",
                    Code = "SECOND",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });

            db.Batches.Add(new Batch
            {
                Id = 1,
                CompanyId = 1,
                MedicineId = 1,
                BatchNumber = "BATCH-001",
                NormalizedBatchNumber = "BATCH-001",
                ExpiryDate = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(2),
                PurchasePrice = 5.50m,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });

            db.InventoryStocks.Add(new InventoryStock
            {
                CompanyId = 1,
                WarehouseId = 1,
                BatchId = 1,
                Quantity = 10,
                ReservedQuantity = 3,
                CreatedAt = DateTime.UtcNow,
                RowVersion = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }
            });

            db.SaveChanges();
        }

        public InventoryTransactionService CreateService(IEnumerable<string>? permissions = null)
        {
            var context = new CurrentUserContext();
            context.SetUser(new AuthenticatedUser
            {
                UserId = 1,
                Username = "phase7tester",
                DisplayName = "Phase 7 Tester",
                Permissions = (permissions ?? AllPermissions).ToArray(),
                AuthorizedCompanies = new[]
                {
                    new AuthorizedCompany
                    {
                        CompanyId = 1,
                        CompanyName = "Test Company",
                        CanView = true,
                        CanCreate = true,
                        CanEdit = true
                    }
                },
                IsGlobalAdmin = false
            });

            return new InventoryTransactionService(
                new PermissionService(context),
                new CompanyAccessService(context),
                new SequentialTransactionNumberAllocator(),
                () => new TestAppDbContext(_options));
        }

        public InventoryStock GetStock(int warehouseId = 1, int batchId = 1)
        {
            using var db = new TestAppDbContext(_options);
            return db.InventoryStocks
                .AsNoTracking()
                .Single(s => s.CompanyId == 1 && s.WarehouseId == warehouseId && s.BatchId == batchId);
        }

        public byte[] GetStockRowVersion(int warehouseId = 1, int batchId = 1)
            => GetStock(warehouseId, batchId).RowVersion
               ?? throw new InvalidOperationException("The seeded stock row is missing a concurrency token.");

        public int CountTransactions()
        {
            using var db = new TestAppDbContext(_options);
            return db.InventoryTransactions.Count();
        }

        public void Dispose() => _connection.Dispose();

        private sealed class SequentialTransactionNumberAllocator : ITransactionNumberAllocator
        {
            private int _next;

            public Task<string> AllocateAsync(
                AppDbContext db,
                int companyId,
                DateTime transactionDateUtc,
                CancellationToken cancellationToken = default)
            {
                int value = Interlocked.Increment(ref _next);
                return Task.FromResult($"TEST-{companyId:D3}-{value:D6}");
            }
        }
    }
}
