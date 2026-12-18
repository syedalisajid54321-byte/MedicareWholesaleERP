using MedicareWholesale.Wpf.Models;
using MedicareWholesale.Wpf.Services;
using Xunit;

namespace MedicareWholesale.Tests
{
    public sealed class Phase8ServiceTests
    {
        [Fact]
        public async Task Supplier_Create_KeepsOpeningAndDerivedBalancesSeparate()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateSupplierService();

            ServiceResult<Supplier> result = await service.CreateAsync(1, NewSupplier("Acme Pharma", 125.50m));

            Assert.True(result.Success, result.Message);
            Supplier saved = harness.GetSupplier(result.Value!.SupplierId);
            Assert.Equal(125.50m, saved.OpeningBalance);
            Assert.Equal(0m, saved.TransactionBalance);
            Assert.Equal(125.50m, saved.CurrentBalance);
            Assert.Equal("ACME PHARMA", saved.NormalizedName);
            Assert.True(saved.IsActive);
            Assert.Equal(1, harness.CountSupplierAuditLogs());
        }

        [Fact]
        public async Task Supplier_Create_RejectsBlankName()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateSupplierService();

            ServiceResult<Supplier> result = await service.CreateAsync(1, NewSupplier("   "));

            Assert.False(result.Success);
            Assert.Contains("name is required", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, harness.CountSupplierAuditLogs());
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(1.234)]
        public async Task Supplier_Create_RejectsInvalidOpeningBalance(decimal openingBalance)
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateSupplierService();

            ServiceResult<Supplier> result = await service.CreateAsync(1, NewSupplier("Balance Test", openingBalance));

            Assert.False(result.Success);
            Assert.Contains("opening balance", result.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Supplier_Create_RejectsDuplicateNameForSameCompany()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateSupplierService();

            Assert.True((await service.CreateAsync(1, NewSupplier("Acme Pharma"))).Success);
            ServiceResult<Supplier> duplicate = await service.CreateAsync(1, NewSupplier("  acme pharma  "));

            Assert.False(duplicate.Success);
            Assert.Contains("already exists", duplicate.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Supplier_Create_AllowsSameNameForDifferentCompany()
        {
            using var harness = new Phase8TestHarness();
            harness.GrantSecondCompanyAccess();
            var first = harness.CreateSupplierService();
            var second = harness.CreateSupplierService(includeSecondCompany: true);

            Assert.True((await first.CreateAsync(1, NewSupplier("Shared Supplier Name"))).Success);
            ServiceResult<Supplier> secondResult =
                await second.CreateAsync(2, NewSupplier("SHARED SUPPLIER NAME"));

            Assert.True(secondResult.Success, secondResult.Message);
            Assert.Equal(2, harness.GetSupplier(secondResult.Value!.SupplierId).CompanyId);
        }

        [Fact]
        public async Task Supplier_Create_RejectsCompanyWithoutAccess()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateSupplierService();

            ServiceResult<Supplier> result = await service.CreateAsync(2, NewSupplier("Unauthorized"));

            Assert.False(result.Success);
            Assert.Contains("access", result.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Supplier_Create_RequiresCreatePermission()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateSupplierService(
                Phase8TestHarness.AllPermissions.Where(p => p != "suppliers.create"));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.CreateAsync(1, NewSupplier("No Permission")));
        }

        [Fact]
        public async Task Supplier_Update_ChangesMasterDataButNotFinancialFields()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateSupplierService();
            Supplier created = (await service.CreateAsync(1, NewSupplier("Acme Pharma", 200m))).Value!;

            var edit = new Supplier
            {
                SupplierId = created.SupplierId,
                RowVersion = created.RowVersion,
                Name = "Acme Pharmaceuticals",
                ContactPerson = "Jane Doe",
                Phone = "555-0100",
                OpeningBalance = 9999m,
                TransactionBalance = 8888m,
                CurrentBalance = 8888m
            };

            ServiceResult<Supplier> result = await service.UpdateAsync(1, edit);

            Assert.True(result.Success, result.Message);
            Supplier saved = harness.GetSupplier(created.SupplierId);
            Assert.Equal("Acme Pharmaceuticals", saved.Name);
            Assert.Equal("Jane Doe", saved.ContactPerson);
            Assert.Equal(200m, saved.OpeningBalance);
            Assert.Equal(0m, saved.TransactionBalance);
            Assert.Equal(200m, saved.CurrentBalance);
            Assert.Equal(2, harness.CountSupplierAuditLogs());
        }

        [Fact]
        public async Task Supplier_Update_RequiresEditPermission()
        {
            using var harness = new Phase8TestHarness();
            var creator = harness.CreateSupplierService();
            Supplier created = (await creator.CreateAsync(1, NewSupplier("Acme Pharma"))).Value!;
            var editor = harness.CreateSupplierService(
                Phase8TestHarness.AllPermissions.Where(p => p != "suppliers.edit"));
            var edit = NewSupplier("Acme Pharma");
            edit.SupplierId = created.SupplierId;
            edit.RowVersion = created.RowVersion;

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => editor.UpdateAsync(1, edit));
        }

        [Fact]
        public async Task Supplier_Update_RejectsStaleRowVersion()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateSupplierService();
            Supplier created = (await service.CreateAsync(1, NewSupplier("Acme Pharma"))).Value!;
            harness.ChangeSupplierRowVersion(created.SupplierId);

            var staleEdit = NewSupplier("Changed Name");
            staleEdit.SupplierId = created.SupplierId;
            staleEdit.RowVersion = created.RowVersion;

            ServiceResult<Supplier> result = await service.UpdateAsync(1, staleEdit);

            Assert.False(result.Success);
            Assert.Contains("another user", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("Acme Pharma", harness.GetSupplier(created.SupplierId).Name);
        }

        [Fact]
        public async Task Supplier_SetActive_BlocksDeactivationWithOutstandingBalance()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateSupplierService();
            Supplier created = (await service.CreateAsync(1, NewSupplier("Owing Supplier", 75m))).Value!;

            ServiceResult<Supplier> result = await service.SetActiveAsync(1, created.SupplierId, false);

            Assert.False(result.Success);
            Assert.Contains("outstanding balance", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.True(harness.GetSupplier(created.SupplierId).IsActive);
        }

        [Fact]
        public async Task Supplier_SetActive_DeactivatesZeroBalanceSupplierAndAudits()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateSupplierService();
            Supplier created = (await service.CreateAsync(1, NewSupplier("Inactive Supplier"))).Value!;

            ServiceResult<Supplier> result = await service.SetActiveAsync(1, created.SupplierId, false);

            Assert.True(result.Success, result.Message);
            Assert.False(harness.GetSupplier(created.SupplierId).IsActive);
            Assert.Equal(2, harness.CountSupplierAuditLogs());

            ServiceResult<Supplier> repeat = await service.SetActiveAsync(1, created.SupplierId, false);
            Assert.False(repeat.Success);
            Assert.Contains("already inactive", repeat.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Supplier_Search_FiltersInactiveAndText()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateSupplierService();
            Supplier alpha = (await service.CreateAsync(1, NewSupplier("Alpha Supplies"))).Value!;
            Supplier beta = (await service.CreateAsync(1, NewSupplier("Beta Surgical"))).Value!;
            await service.SetActiveAsync(1, beta.SupplierId, false);

            List<Supplier> active = await service.SearchAsync(1, null, includeInactive: false);
            List<Supplier> all = await service.SearchAsync(1, null, includeInactive: true);
            List<Supplier> searched = await service.SearchAsync(1, "surgical", includeInactive: true);

            Assert.Single(active);
            Assert.Equal(alpha.SupplierId, active[0].SupplierId);
            Assert.Equal(2, all.Count);
            Assert.Single(searched);
            Assert.Equal(beta.SupplierId, searched[0].SupplierId);
        }

        [Fact]
        public async Task Supplier_Reads_RejectsCrossCompanyRecord()
        {
            using var harness = new Phase8TestHarness();
            harness.GrantSecondCompanyAccess();
            var first = harness.CreateSupplierService();
            var second = harness.CreateSupplierService(includeSecondCompany: true);
            Supplier created = (await first.CreateAsync(1, NewSupplier("Company One Supplier"))).Value!;

            Supplier? found = await second.GetByIdAsync(2, created.SupplierId);

            Assert.Null(found);
        }

        [Fact]
        public async Task Customer_Create_KeepsOpeningAndDerivedBalancesSeparate()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateCustomerService();

            ServiceResult<Customer> result = await service.CreateAsync(
                1, NewCustomer("Global Pharmacy", 300m, 1000m));

            Assert.True(result.Success, result.Message);
            Customer saved = harness.GetCustomer(result.Value!.CustomerId);
            Assert.Equal(300m, saved.OpeningBalance);
            Assert.Equal(0m, saved.TransactionBalance);
            Assert.Equal(300m, saved.CurrentBalance);
            Assert.Equal(1000m, saved.CreditLimit);
            Assert.Equal("GLOBAL PHARMACY", saved.NormalizedName);
            Assert.Equal(1, harness.CountCustomerAuditLogs());
        }

        [Fact]
        public async Task Customer_Create_RejectsInvalidCreditLimit()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateCustomerService();

            ServiceResult<Customer> negative = await service.CreateAsync(1, NewCustomer("Negative Limit", 0m, -5m));
            ServiceResult<Customer> precision = await service.CreateAsync(1, NewCustomer("Precise Limit", 0m, 10.001m));

            Assert.False(negative.Success);
            Assert.Contains("credit limit", negative.Message, StringComparison.OrdinalIgnoreCase);
            Assert.False(precision.Success);
            Assert.Contains("credit limit", precision.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Customer_Create_RejectsInvalidEmail()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateCustomerService();
            Customer input = NewCustomer("Bad Email");
            input.Email = "not-an-email";

            ServiceResult<Customer> result = await service.CreateAsync(1, input);

            Assert.False(result.Success);
            Assert.Contains("email", result.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Customer_Create_IsUniqueAcrossCompanies()
        {
            using var harness = new Phase8TestHarness();
            harness.GrantSecondCompanyAccess();
            var first = harness.CreateCustomerService();
            var second = harness.CreateCustomerService(includeSecondCompany: true);
            Assert.True((await first.CreateAsync(1, NewCustomer("One Global Account"))).Success);

            ServiceResult<Customer> duplicate =
                await second.CreateAsync(2, NewCustomer("  ONE GLOBAL ACCOUNT  "));

            Assert.False(duplicate.Success);
            Assert.Contains("already exists", duplicate.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Customer_Create_RejectsCompanyWithoutAccess()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateCustomerService();

            ServiceResult<Customer> result = await service.CreateAsync(2, NewCustomer("No Access"));

            Assert.False(result.Success);
            Assert.Contains("access", result.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task Customer_Create_RequiresCreatePermission()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateCustomerService(
                Phase8TestHarness.AllPermissions.Where(p => p != "customers.create"));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.CreateAsync(1, NewCustomer("No Permission")));
        }

        [Fact]
        public async Task Customer_Update_ChangesCreditLimitButNotBalances()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateCustomerService();
            Customer created = (await service.CreateAsync(1, NewCustomer("Credit Customer", 250m, 500m))).Value!;

            var edit = NewCustomer("Credit Customer Renamed", 9999m, 2000m);
            edit.CustomerId = created.CustomerId;
            edit.RowVersion = created.RowVersion;
            edit.TransactionBalance = 8888m;
            edit.CurrentBalance = 8888m;

            ServiceResult<Customer> result = await service.UpdateAsync(1, edit);

            Assert.True(result.Success, result.Message);
            Customer saved = harness.GetCustomer(created.CustomerId);
            Assert.Equal("Credit Customer Renamed", saved.Name);
            Assert.Equal(250m, saved.OpeningBalance);
            Assert.Equal(0m, saved.TransactionBalance);
            Assert.Equal(250m, saved.CurrentBalance);
            Assert.Equal(2000m, saved.CreditLimit);
            Assert.Equal(2, harness.CountCustomerAuditLogs());
        }

        [Fact]
        public async Task Customer_Update_RejectsStaleRowVersion()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateCustomerService();
            Customer created = (await service.CreateAsync(1, NewCustomer("Stale Customer"))).Value!;
            harness.ChangeCustomerRowVersion(created.CustomerId);

            var staleEdit = NewCustomer("Changed Customer");
            staleEdit.CustomerId = created.CustomerId;
            staleEdit.RowVersion = created.RowVersion;

            ServiceResult<Customer> result = await service.UpdateAsync(1, staleEdit);

            Assert.False(result.Success);
            Assert.Contains("another user", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("Stale Customer", harness.GetCustomer(created.CustomerId).Name);
        }

        [Fact]
        public async Task Customer_Update_RequiresEditPermission()
        {
            using var harness = new Phase8TestHarness();
            var creator = harness.CreateCustomerService();
            Customer created = (await creator.CreateAsync(1, NewCustomer("Permission Customer"))).Value!;
            var editor = harness.CreateCustomerService(
                Phase8TestHarness.AllPermissions.Where(p => p != "customers.edit"));
            var edit = NewCustomer("Permission Customer");
            edit.CustomerId = created.CustomerId;
            edit.RowVersion = created.RowVersion;

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => editor.UpdateAsync(1, edit));
        }

        [Fact]
        public async Task Customer_SetActive_BlocksDeactivationWithOutstandingBalance()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateCustomerService();
            Customer created = (await service.CreateAsync(1, NewCustomer("Owing Customer", 90m, 500m))).Value!;

            ServiceResult<Customer> result = await service.SetActiveAsync(1, created.CustomerId, false);

            Assert.False(result.Success);
            Assert.Contains("outstanding balance", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.True(harness.GetCustomer(created.CustomerId).IsActive);
        }

        [Fact]
        public async Task Customer_SetActive_DeactivatesZeroBalanceCustomerAndAudits()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateCustomerService();
            Customer created = (await service.CreateAsync(1, NewCustomer("Inactive Customer"))).Value!;

            ServiceResult<Customer> result = await service.SetActiveAsync(1, created.CustomerId, false);

            Assert.True(result.Success, result.Message);
            Assert.False(harness.GetCustomer(created.CustomerId).IsActive);
            Assert.Equal(2, harness.CountCustomerAuditLogs());
        }

        [Fact]
        public async Task Customer_SetActive_RequiresDeactivatePermission()
        {
            using var harness = new Phase8TestHarness();
            var creator = harness.CreateCustomerService();
            Customer created = (await creator.CreateAsync(1, NewCustomer("Guarded Customer"))).Value!;
            var denier = harness.CreateCustomerService(
                Phase8TestHarness.AllPermissions.Where(p => p != "customers.deactivate"));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => denier.SetActiveAsync(1, created.CustomerId, false));
        }

        [Fact]
        public async Task Customer_Reads_SearchAndActiveFilterWork()
        {
            using var harness = new Phase8TestHarness();
            var service = harness.CreateCustomerService();
            Customer alpha = (await service.CreateAsync(1, NewCustomer("Alpha Clinic"))).Value!;
            Customer beta = (await service.CreateAsync(1, NewCustomer("Beta Clinic"))).Value!;
            await service.SetActiveAsync(1, beta.CustomerId, false);

            List<Customer> active = await service.SearchAsync(1, null, includeInactive: false);
            List<Customer> all = await service.SearchAsync(1, "clinic", includeInactive: true);

            Assert.Single(active);
            Assert.Equal(alpha.CustomerId, active[0].CustomerId);
            Assert.Equal(2, all.Count);
        }

        private static Supplier NewSupplier(string name, decimal openingBalance = 0m) => new()
        {
            Name = name,
            ContactPerson = "Contact",
            Phone = "555-1000",
            Email = "contact@example.com",
            Address = "1 Main Street",
            City = "Kabul",
            Country = "Afghanistan",
            OpeningBalance = openingBalance,
            Notes = "Phase 8 test supplier"
        };

        private static Customer NewCustomer(
            string name,
            decimal openingBalance = 0m,
            decimal creditLimit = 0m) => new()
        {
            Name = name,
            ContactPerson = "Contact",
            Phone = "555-2000",
            Email = "contact@example.com",
            Address = "2 Main Street",
            City = "Kabul",
            Country = "Afghanistan",
            OpeningBalance = openingBalance,
            CreditLimit = creditLimit,
            Notes = "Phase 8 test customer"
        };
    }
}
