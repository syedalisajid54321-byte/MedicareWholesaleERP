# Phase 8 Implementation Report — Suppliers & Customers

## 1. Status

Phase 8 source code, migration source, SQL review/apply/rollback scripts, permissions, MVVM screens, and automated tests are implemented.

**Database changes actually applied: NONE.** The rehearsal database remains at 8 migrations with latest `20261215175442_Phase7InventoryLedger`. Phase 9 was not started.

No Phase 1–7 business behavior was rewritten. The original restored UI was preserved; Phase 8 adds narrow navigation entries and new module windows using the original shared resource dictionary.

## 2. Files created

### Models

- `MedicareWholesale.Wpf/Models/Supplier.cs`
- `MedicareWholesale.Wpf/Models/Customer.cs`
- `MedicareWholesale.Wpf/Models/SupplierAuditLog.cs`
- `MedicareWholesale.Wpf/Models/CustomerAuditLog.cs`

### EF configurations

- `MedicareWholesale.Wpf/Data/Configurations/SupplierConfiguration.cs`
- `MedicareWholesale.Wpf/Data/Configurations/CustomerConfiguration.cs`
- `MedicareWholesale.Wpf/Data/Configurations/SupplierAuditLogConfiguration.cs`
- `MedicareWholesale.Wpf/Data/Configurations/CustomerAuditLogConfiguration.cs`

### Services

- `MedicareWholesale.Wpf/Services/SupplierService.cs`
- `MedicareWholesale.Wpf/Services/CustomerService.cs`
- `MedicareWholesale.Wpf/Services/PartnerValidation.cs`

### View models and views

- `MedicareWholesale.Wpf/ViewModels/SupplierViewModel.cs`
- `MedicareWholesale.Wpf/ViewModels/CustomerViewModel.cs`
- `MedicareWholesale.Wpf/Views/SupplierWindow.xaml(.cs)`
- `MedicareWholesale.Wpf/Views/CustomerWindow.xaml(.cs)`

### Migration and review artifacts

- `MedicareWholesale.Wpf/Migrations/20261218093209_Phase8SuppliersAndCustomers.cs`
- `MedicareWholesale.Wpf/Migrations/20261218093209_Phase8SuppliersAndCustomers.Designer.cs`
- `docs/Phase8_Suppliers_Customers_Migration.sql`
- `docs/Phase8_Suppliers_Customers_Rollback.sql`
- `docs/Phase8_Suppliers_Customers_Verification.sql`
- `docs/Phase8_Suppliers_Customers_Migration_Review.md`
- `docs/Phase8_Implementation_Report.md`

### Tests

- `MedicareWholesale.Tests/Phase8TestHarness.cs`
- `MedicareWholesale.Tests/Phase8ServiceTests.cs`

## 3. Files modified

- `MedicareWholesale.Wpf/Data/AppDbContext.cs` — added four Phase 8 `DbSet`s only.
- `MedicareWholesale.Wpf/Data/Configurations/PermissionConfiguration.cs` — added permission IDs 28–33.
- `MedicareWholesale.Wpf/Data/Configurations/RolePermissionConfiguration.cs` — added Phase 8 grants to existing non-admin roles.
- `MedicareWholesale.Wpf/Services/AppServices.cs` — registered the two services and two window factories.
- `MedicareWholesale.Wpf/ViewModels/MainShellViewModel.cs` — added permission-gated commands/properties.
- `MedicareWholesale.Wpf/Views/MainShellWindow.xaml` — added exactly two navigation buttons using the original `NavButton` style and `BoolToVis`.
- `MedicareWholesale.Tests/TestAppDbContext.cs` — added isolated SQLite mappings for the new entities and made row-version columns concurrency tokens.
- `MedicareWholesale.Wpf/Migrations/AppDbContextModelSnapshot.cs` — updated by EF migration scaffolding.
- The 19 presentation files restored earlier were left in their exact original form; the unused redesign files were left physically present but unreferenced.

## 4. Data model

### Supplier

Supplier master data is company-scoped. A supplier belongs to exactly one active company, and duplicate normalized names are rejected per company. The company FK uses `ON DELETE NO ACTION`.

Balances are stored as `decimal(18,2)`:

- `OpeningBalance` is user-owned only at creation.
- `TransactionBalance` is system-owned and starts at zero; Phase 8 posts no purchasing transactions.
- `CurrentBalance = OpeningBalance + TransactionBalance`, enforced by a database check constraint and never accepted from an edit request.

### Customer

The customer account is global by design so one customer identity is preserved across companies. Duplicate normalized names are rejected globally. Every service call still verifies the caller's global permission and database-backed access to the selected active company; there is no company column on the customer table.

The same decimal balance separation applies, plus a non-negative `decimal(18,2)` credit limit that may be edited as master data.

### Audit logs

`SupplierAuditLogs` and `CustomerAuditLogs` are append-only records of create, update, activate, and deactivate actions. Each row records UTC time, actor id/name, action, and details. Audit rows are inserted in the same database transaction as the master-data change.

## 5. Operations implemented

- Create supplier/customer with trimmed text, normalized duplicate key, validated email, non-negative money, and at most two decimal places.
- Edit master data with a required current rowversion; stale edits are rejected.
- View details by selecting a row; the form is populated from that row.
- Search by name, normalized name, contact, phone, alternative phone, email, city, or country.
- Active-only default listing plus an explicit include-inactive option.
- Activate/deactivate without delete. Deactivating an already inactive or already active record is a no-op with a clear message.
- Deactivation is blocked while `CurrentBalance` is non-zero.
- All reads and writes recheck `PermissionService` and `CompanyAccessService`.

## 6. Permissions

Existing IDs 13 (`customers.view`) and 14 (`customers.create`) were reused.

| Id | Code | Manager | Cashier | Storekeeper |
|---:|---|---|---|---|
| 28 | `suppliers.view` | Granted | No | Granted |
| 29 | `suppliers.create` | Granted | No | Granted |
| 30 | `suppliers.edit` | Granted | No | Granted |
| 31 | `suppliers.deactivate` | Granted | No | Granted |
| 32 | `customers.edit` | Granted | Granted | No |
| 33 | `customers.deactivate` | Granted | No | No |

Administrator retains the existing global-admin bypass. No authentication, company management, or Phase 1–7 permission was changed.

## 7. UI

Implemented in the restored original Midnight Navy / Royal Blue style using the existing `ModuleStyles.xaml` keys. No redesigned theme files are referenced.

- Supplier window: register, search, include-inactive filter, details form, opening balance (creation only), read-only current balance, save, activate, deactivate, and status line.
- Customer window: same operations plus editable credit limit.
- Main shell: two permission-aware navigation buttons only.

The screens were compiled and static-checked for resource keys. Interactive click-through was not performed because no login credentials were supplied and the migration was not applied.

## 8. Build and tests

Final commands actually executed:

- `dotnet build MedicareWholesale.slnx --configuration Debug`
  - `0 Error(s)`
  - 4 pre-existing `NU1903` warnings from test-only NuGet packages.
- `dotnet test MedicareWholesale.slnx --configuration Debug`
  - `Passed: 40, Failed: 0, Skipped: 0`.
- `dotnet ef migrations has-pending-model-changes`
  - `No changes have been made to the model since the last migration.`

Tests use only in-memory SQLite with isolated seeded data. They cover create, balanced financial fields, validation, email/money/credit-limit rules, duplicate prevention, per-company and global uniqueness rules, company-access denial, permission denial, edits that cannot rewrite derived balances, stale rowversion rejection, safe deactivation, outstanding-balance guards, audit rows, search, active filtering, and cross-company read isolation. The 12 Phase 1–7 tests continue to pass unchanged.

## 9. Database preparation and migration status

Authorized rehearsal target verified:

- `@@SERVERNAME = DESKTOP-M57J4EO\SQLEXPRESS`
- `DB_NAME() = MedicareWholesaleDB_Phase3A_Rehearsal`
- Migration count `8`, latest `20261215175442_Phase7InventoryLedger`
- Phase 7 markers: 3 tables, 13 indexes, 10 FKs, 12 checks, 2 triggers
- Permissions `27`, role grants `48`, companies `1`, users `2`
- Phase 8 tables/permissions/grants absent

Rehearsal-only backup created and verified:

- `C:\MedicareWholesale\DB_Backups\MedicareWholesaleDB_Phase3A_Rehearsal_BeforePhase8_20261218_013031.bak`
- SHA-256 `F28FC5438B20A038881D4FA7E249343CCF45F2F05186B44B5B1C08DE029651B4`
- `RESTORE VERIFYONLY WITH CHECKSUM`: valid

Generated but **not applied**:

- Migration: `20261218093209_Phase8SuppliersAndCustomers`
- Apply script: `docs/Phase8_Suppliers_Customers_Migration.sql`
- Rollback script: `docs/Phase8_Suppliers_Customers_Rollback.sql`
- Review: `docs/Phase8_Suppliers_Customers_Migration_Review.md`

The apply script contains identity preflight, collision checks, a Phase 7/business-data baseline, schema creation, permission seed, and postchecks before commit. Protected databases `MedicareWholesaleDB` and `MedicareWholesaleDB_RestoreTest` were not accessed.

## 10. Limitations and outstanding issues

- The migration is intentionally hard-blocked to the rehearsal target and must be revised before production deployment.
- No purchasing or sales transactions are part of Phase 8; transaction-derived balances remain zero until a later authorized phase.
- Interactive module walkthrough remains unavailable without credentials and applied schema.
- Rollback drops the new empty schema and seed rows, but cannot undo business data created after apply.
- Test-only NuGet advisories remain; they do not affect the WPF application package set.

## 11. Exact next step

No further action will be taken automatically. The exact next step is:

> Explicitly authorize applying `docs/Phase8_Suppliers_Customers_Migration.sql` to `DESKTOP-M57J4EO\SQLEXPRESS / MedicareWholesaleDB_Phase3A_Rehearsal`.

Only after that approval should the script be applied once, followed by read-only verification with `docs/Phase8_Suppliers_Customers_Verification.sql`. Phase 9 remains blocked.
