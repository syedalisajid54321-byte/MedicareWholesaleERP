using MedicareWholesale.Wpf.Data;
using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MedicareWholesale.Tests
{
    /// <summary>
    /// Isolated SQLite harness for Phase 8. It never opens the rehearsal or protected
    /// SQL Server databases; only the injected TestAppDbContext factory is used.
    /// </summary>
    public sealed class Phase8TestHarness : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly DbContextOptions<AppDbContext> _options;

        public static readonly string[] AllPermissions =
        {
            "suppliers.view",
            "suppliers.create",
            "suppliers.edit",
            "suppliers.deactivate",
            "customers.view",
            "customers.create",
            "customers.edit",
            "customers.deactivate"
        };

        public Phase8TestHarness()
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
                    CompanyName = "Primary Company",
                    NormalizedCompanyName = "PRIMARY COMPANY",
                    Currency = "AFN",
                    IsActive = true
                },
                new Company
                {
                    Id = 2,
                    CompanyName = "Secondary Company",
                    NormalizedCompanyName = "SECONDARY COMPANY",
                    Currency = "USD",
                    IsActive = true
                });

            db.Users.Add(new User
            {
                Id = 1,
                Username = "phase8tester",
                NormalizedUsername = "PHASE8TESTER",
                DisplayName = "Phase 8 Tester",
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

            db.SaveChanges();
        }

        public SupplierService CreateSupplierService(
            IEnumerable<string>? permissions = null,
            bool includeSecondCompany = false,
            bool globalAdmin = false)
        {
            var context = CreateContext(permissions, includeSecondCompany, globalAdmin);
            return new SupplierService(
                new PermissionService(context),
                new CompanyAccessService(context),
                () => new TestAppDbContext(_options));
        }

        public CustomerService CreateCustomerService(
            IEnumerable<string>? permissions = null,
            bool includeSecondCompany = false,
            bool globalAdmin = false)
        {
            var context = CreateContext(permissions, includeSecondCompany, globalAdmin);
            return new CustomerService(
                new PermissionService(context),
                new CompanyAccessService(context),
                () => new TestAppDbContext(_options));
        }

        public void GrantSecondCompanyAccess()
        {
            using var db = new TestAppDbContext(_options);
            if (db.UserCompanyAccess.Any(x => x.UserId == 1 && x.CompanyId == 2))
            {
                return;
            }

            db.UserCompanyAccess.Add(new UserCompanyAccess
            {
                UserId = 1,
                CompanyId = 2,
                CanView = true,
                CanCreate = true,
                CanEdit = true,
                CanDelete = false,
                CreatedAt = DateTime.UtcNow
            });
            db.SaveChanges();
        }

        public Supplier GetSupplier(int supplierId)
        {
            using var db = new TestAppDbContext(_options);
            return db.Suppliers.AsNoTracking().Single(x => x.SupplierId == supplierId);
        }

        public Customer GetCustomer(int customerId)
        {
            using var db = new TestAppDbContext(_options);
            return db.Customers.AsNoTracking().Single(x => x.CustomerId == customerId);
        }

        public int CountSupplierAuditLogs()
        {
            using var db = new TestAppDbContext(_options);
            return db.SupplierAuditLogs.Count();
        }

        public int CountCustomerAuditLogs()
        {
            using var db = new TestAppDbContext(_options);
            return db.CustomerAuditLogs.Count();
        }

        public void ChangeSupplierRowVersion(int supplierId)
        {
            using var db = new TestAppDbContext(_options);
            db.Database.ExecuteSqlRaw(
                "UPDATE [Suppliers] SET [RowVersion] = randomblob(8) WHERE [SupplierId] = {0}",
                supplierId);
        }

        public void ChangeCustomerRowVersion(int customerId)
        {
            using var db = new TestAppDbContext(_options);
            db.Database.ExecuteSqlRaw(
                "UPDATE [Customers] SET [RowVersion] = randomblob(8) WHERE [CustomerId] = {0}",
                customerId);
        }

        public void Dispose() => _connection.Dispose();

        private static CurrentUserContext CreateContext(
            IEnumerable<string>? permissions,
            bool includeSecondCompany,
            bool globalAdmin)
        {
            var companies = new List<AuthorizedCompany>
            {
                new AuthorizedCompany
                {
                    CompanyId = 1,
                    CompanyName = "Primary Company",
                    CanView = true,
                    CanCreate = true,
                    CanEdit = true
                }
            };

            if (includeSecondCompany)
            {
                companies.Add(new AuthorizedCompany
                {
                    CompanyId = 2,
                    CompanyName = "Secondary Company",
                    CanView = true,
                    CanCreate = true,
                    CanEdit = true
                });
            }

            var context = new CurrentUserContext();
            context.SetUser(new AuthenticatedUser
            {
                UserId = 1,
                Username = "phase8tester",
                DisplayName = "Phase 8 Tester",
                Permissions = (permissions ?? AllPermissions).ToArray(),
                AuthorizedCompanies = companies,
                IsGlobalAdmin = globalAdmin
            });
            return context;
        }
    }
}
