# Phase 7 Implementation Report — Auditable Inventory Transaction Engine

## 1. Status

Phase 7 source code, migration source, SQL script, permissions, screens, and automated tests are implemented.

**Database changes actually applied: NONE.** The migration was not executed. The rehearsal database remains at Phase 6. Phase 8 was not started.

## 2. Files and areas changed

### New inventory ledger model

- `MedicareWholesale.Wpf/Models/InventoryEnums.cs`
- `MedicareWholesale.Wpf/Models/InventoryTransaction.cs`
- `MedicareWholesale.Wpf/Models/InventoryTransactionLine.cs`
- `MedicareWholesale.Wpf/Models/InventoryTransactionCounter.cs`
- `MedicareWholesale.Wpf/Data/Configurations/InventoryTransactionConfiguration.cs`
- `MedicareWholesale.Wpf/Data/Configurations/InventoryTransactionLineConfiguration.cs`
- `MedicareWholesale.Wpf/Data/Configurations/InventoryTransactionCounterConfiguration.cs`

### Posting engine and read services

- `MedicareWholesale.Wpf/Services/InventoryTransactionService.cs`
  - `ITransactionNumberAllocator`
  - `SqlTransactionNumberAllocator`
  - `InventoryTransactionService`
  - Request/filter/result types
- `MedicareWholesale.Wpf/Services/InventoryService.cs`
  - Read-only dashboard service with search, warehouse filter, stock alerts, and expiry window
- Removed obsolete `InventoryOperationService.cs` audit-log-only implementation.

### Context and permissions

- `MedicareWholesale.Wpf/Data/AppDbContext.cs`
  - Added ledger `DbSet`s.
  - Added injectable `DbContextOptions<AppDbContext>` constructor for isolated tests.
- `MedicareWholesale.Wpf/Data/Configurations/BatchConfiguration.cs`
  - Added `(CompanyId, MedicineId, Id)` alternate key for company/medicine-proof batch FKs.
- `MedicareWholesale.Wpf/Data/Configurations/PermissionConfiguration.cs`
- `MedicareWholesale.Wpf/Data/Configurations/RolePermissionConfiguration.cs`

### MVVM screens

- `MedicareWholesale.Wpf/ViewModels/InventoryViewModel.cs` — dashboard and navigation commands.
- `MedicareWholesale.Wpf/ViewModels/InventoryPostingLineViewModel.cs` — draft line with concurrency tokens.
- `MedicareWholesale.Wpf/ViewModels/InventoryTransactionViewModel.cs` — posting console.
- `MedicareWholesale.Wpf/ViewModels/InventoryHistoryViewModel.cs` — filters and history/report mode.
- `MedicareWholesale.Wpf/ViewModels/InventoryTransactionDetailViewModel.cs` — immutable document view.
- `MedicareWholesale.Wpf/ViewModels/MainShellViewModel.cs` — navigation and permission gating.
- `MedicareWholesale.Wpf/ViewModels/ModuleViewModelBase.cs` — status color support.
- `MedicareWholesale.Wpf/Views/InventoryWindow.xaml` — replaced stale direct-stock editor with read-only monitor and alerts.
- `MedicareWholesale.Wpf/Views/InventoryTransactionWindow.xaml(.cs)` — new posting console.
- `MedicareWholesale.Wpf/Views/InventoryHistoryWindow.xaml(.cs)` — new movement history.
- `MedicareWholesale.Wpf/Views/InventoryTransactionDetailWindow.xaml(.cs)` — new transaction detail.
- `MedicareWholesale.Wpf/Views/MainShellWindow.xaml` — new navigation entries.
- `MedicareWholesale.Wpf/Views/CategoryWindow.xaml`, `WarehouseWindow.xaml`, `BatchWindow.xaml`, `MedicineWindow.xaml` — search/filter UI completed.
- `MedicareWholesale.Wpf/Services/AppServices.cs` — composition-root wiring for all new services, view models, windows, and dialog actions.

### Migration and review artifacts

- `MedicareWholesale.Wpf/Migrations/20261215175442_Phase7InventoryLedger.cs`
- `MedicareWholesale.Wpf/Migrations/20261215175442_Phase7InventoryLedger.Designer.cs`
- `MedicareWholesale.Wpf/Migrations/AppDbContextModelSnapshot.cs`
- `docs/Phase7_InventoryLedger_Migration.sql`
- `docs/Phase7_InventoryLedger_Migration_Review.md`
- `docs/Phase7_Implementation_Report.md`

### Tests

- `MedicareWholesale.Tests/MedicareWholesale.Tests.csproj`
- `MedicareWholesale.Tests/TestAppDbContext.cs`
- `MedicareWholesale.Tests/InventoryTestHarness.cs`
- `MedicareWholesale.Tests/InventoryTransactionServiceTests.cs`
- `MedicareWholesale.slnx` — test project added.

## 3. Entities and ledger design

### `InventoryTransaction`

- Immutable posted document with `Id`, `CompanyId`, unique company transaction number, type, status, UTC dates, reference, reason, creator/poster audit IDs, and rowversion.
- Alternate key `(CompanyId, Id)` supports company-owned references.
- Reversal documents reference the original using `(ReversalOfCompanyId, ReversalOfTransactionId)` with a composite FK and filtered unique index, preventing duplicate reversals.

### `InventoryTransactionLine`

- Immutable movement line with company, transaction, line number, warehouse, medicine, batch, direction, positive quantity, decimal unit cost, and before/after quantity/reserved balances.
- Composite FKs prove warehouse, medicine, and batch ownership by the same company.
- The batch FK also proves the line's batch belongs to the line's medicine.

### `InventoryTransactionCounter`

- Per-company, per-day sequence.
- Production allocator uses `UPDLOCK, HOLDLOCK` inside the posting transaction.
- Tests use a deterministic allocator without touching SQL Server.

Posted headers and their lines are protected by SQL Server triggers. Corrections are new reversal documents; posted rows are never edited or deleted.

## 4. Permissions

| Id | Code | Manager | Cashier | Storekeeper |
|---:|---|---|---|---|
| 23 | `inventory.transactions.view` | Granted | Granted | Granted |
| 24 | `inventory.transactions.post` | Granted | No | Granted |
| 25 | `inventory.transactions.adjust` | Granted | No | No |
| 26 | `inventory.transactions.reverse` | Granted | No | No |
| 27 | `inventory.reports.view` | Granted | No | Granted |

Global admin bypass remains intact. Service-level checks call `PermissionService.EnsurePermission`, and every service call rechecks DB-backed company access through `CompanyAccessService`.

## 5. Operations

All six operations share the same posting engine:

1. Opening Stock
2. Stock In
3. Stock Out
4. Warehouse Transfer
5. Stock Adjustment
6. Reversal

Every operation posts a header and one or more movement lines in one atomic transaction. Transfers create two lines (source OUT, destination IN). Reversals create a new document with opposite directions and reference the original. Reserved stock cannot be moved. Expired or inactive batches and inactive warehouses are rejected.

## 6. Security, ownership, and concurrency

- All writes and reads are scoped by `CompanyId`.
- Composite company-owned FKs prevent cross-company references.
- `CompanyAccessService` verifies the company exists and is active, then checks persisted user-company grants. Global admins bypass grants but still require an active company.
- Production number allocation reads `@@SERVERNAME` and `DB_NAME()` inside the posting transaction, compares both against the authorized rehearsal identity, then locks a counter row with `UPDLOCK, HOLDLOCK`. Any mismatch blocks the posting before stock or ledger writes occur.
- Posting uses `Serializable` transactions and bounded deadlock retry.
- Stock rowversions are required from the read model and checked before mutation; stale postings are rejected.
- Unique indexes protect transaction numbers, transaction line numbers, and duplicate reversals.
- No direct stock-edit command remains; `InventoryService` is read-only and only `InventoryTransactionService` mutates `InventoryStocks`.

## 7. UI

Implemented in the Midnight Navy / Royal Blue theme using real MVVM commands only:

- Inventory dashboard with low-stock, expiry-watch, out-of-stock, and available totals.
- Search, warehouse, alert filter, and configurable expiry warning window.
- Posting console with transaction type, multi-line draft, quantity, unit cost, transfer destination, adjustment direction, reason, and reversal selection.
- Movement history with number/type/date filters and optional posted-report mode.
- Transaction detail with immutable header, audit fields, movement lines, before/after balances, IN/OUT totals, and value total.
- Navigation entries gated by the new permissions.

Build and static binding review were performed. The screens were not interactively exercised at runtime because the migration was not applied and no test data was written to any database.

## 8. Build and tests

Final commands actually executed:

- `dotnet build MedicareWholesale.slnx --configuration Debug`
  - `0 Error(s)`
  - 2 distinct NuGet advisory warnings (`NU1903`) from test-only packages (shown twice in a full restore-enabled run).
- `dotnet test MedicareWholesale.slnx --configuration Debug`
  - `Passed: 12, Failed: 0, Skipped: 0`
  - Duration approximately 2–3 seconds.
- `dotnet ef migrations has-pending-model-changes`
  - `No changes have been made to the model since the last migration.`

Tests use in-memory SQLite with isolated seeded data and a deterministic number allocator. They cover opening stock, stock in, stock out, transfer, adjustment permission denial, reversal, reserved-stock protection, stale rowversion rejection, duplicate opening stock, company-scope rejection, and authorized/unauthorized database identity enforcement. No protected or rehearsal database was used by tests.

## 9. Migration review

Generated but not applied:

- Source migration: `20261215175442_Phase7InventoryLedger`
- SQL script: `docs/Phase7_InventoryLedger_Migration.sql`
- Review: `docs/Phase7_InventoryLedger_Migration_Review.md`

The migration includes identity preflight, existing-object/permission collision checks, a stock-row-count baseline, schema-only ledger creation, permission grants, immutable triggers, and post-change stock preservation verification. Trigger creation uses dynamic SQL so the script is valid in one EF migration batch. Rollback limitations and the backup/verification procedure are documented in the review file.

## 10. Database verification

Read-only verification on the authorized rehearsal target returned:

- `@@SERVERNAME = DESKTOP-M57J4EO\SQLEXPRESS`
- `DB_NAME() = MedicareWholesaleDB_Phase3A_Rehearsal`
- Migration count `7`, latest `20261213061208_Phase6InventoryFoundation`
- Phase 7 permission count `0`
- Ledger table object IDs `NULL`

Protected databases `MedicareWholesaleDB` and `MedicareWholesaleDB_RestoreTest` were not connected to, read, or modified.

## 11. Limitations

- Migration is intentionally hard-blocked to the authorized rehearsal server/database; production deployment requires a revised, separately reviewed preflight.
- UI runtime behavior was not interactively validated because no migration or business data was written.
- Real two-session SQL deadlock/concurrency stress testing was not performed; concurrency logic was source-reviewed and covered by isolated rowversion tests.
- SQLite tests approximate SQL Server rowversion behavior; production allocator and triggers are exercised only by migration review, not by database execution.
- Rollback drops ledger schema and permissions but cannot undo stock changes made by posted business transactions.
- Test-only NuGet advisories remain; they do not affect the WPF application package set.

## 12. Exact next step

No further action will be taken automatically. The exact next step is:

> Explicitly authorize applying `docs/Phase7_InventoryLedger_Migration.sql` to `DESKTOP-M57J4EO\SQLEXPRESS / MedicareWholesaleDB_Phase3A_Rehearsal`.

After authorization: verify server/database, take and verify a rehearsal-only backup, apply the script once, then verify migration history, ledger objects, triggers, permissions, and preserved stock counts. Phase 8 remains blocked until separately authorized.
