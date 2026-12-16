# Phase 7 Inventory Ledger — Migration Review (NOT APPLIED)

## Status

Migration source generated: `20261215175442_Phase7InventoryLedger`
SQL script generated: `docs/Phase7_InventoryLedger_Migration.sql`

**This migration has not been applied. No Phase 7 database write has been performed.**
The rehearsal database remains at 7 migrations with latest `20261213061208_Phase6InventoryFoundation`.

## Target verification performed (read-only)

- Server: `DESKTOP-M57J4EO\SQLEXPRESS`
- Database: `MedicareWholesaleDB_Phase3A_Rehearsal`
- `@@SERVERNAME` and `DB_NAME()` verified before inspection.
- Protected databases `MedicareWholesaleDB` and `MedicareWholesaleDB_RestoreTest` were not accessed.
- Permission IDs 1–22 confirmed; IDs 23–27 are unused.
- Roles confirmed: Administrator (1), Manager (2), Cashier (3), Storekeeper (4).
- Inventory row counts: Companies 1, Medicines 1, Categories 0, Warehouses 0, Batches 0, InventoryStocks 0, CompanyAuditLogs 0.

## Preflight checks embedded in migration/script

The migration aborts before schema changes when:

- `@@SERVERNAME` or `DB_NAME()` is not the authorized rehearsal target.
- Any ledger table already exists.
- Permission IDs 23–27 or their codes already exist.
- Expected Phase 4B roles are missing.
- Role grants for permissions 23–27 already exist.

A temporary baseline of `InventoryStocks` row count is captured before schema changes and verified unchanged before commit. No existing stock row, quantity, batch, warehouse, medicine, company, or audit row is inserted, updated, deleted, or rewritten. No fabricated opening-balance movements are seeded.

## Expected schema changes

### New tables

- `dbo.InventoryTransactionCounters`
  - PK `(CompanyId, DateKey)`.
  - `NextValue int NOT NULL`, positive checked.
  - `RowVersion rowversion NOT NULL`.
  - FK to `Companies`.

- `dbo.InventoryTransactions`
  - `Id bigint IDENTITY`, alternate key `(CompanyId, Id)`.
  - `TransactionNumber nvarchar(60)`, unique per company.
  - `TransactionType int`, `Status int`, `TransactionDateUtc datetime2(3)`.
  - `Reference`, `Reason`, `CreatedByUserId`, `CreatedAtUtc`, `PostedByUserId`, `PostedAtUtc`.
  - Self-referencing reversal pair `(ReversalOfCompanyId, ReversalOfTransactionId)` with company-ownership composite FK and filtered unique index.
  - `RowVersion rowversion NOT NULL`.
  - Check constraints for non-empty number, type/status ranges, and posted audit fields.

- `dbo.InventoryTransactionLines`
  - `Id bigint IDENTITY`.
  - Company-owned composite FKs to `InventoryTransactions`, `Warehouses`, `Medicines`, and `Batches`.
  - Batch FK uses new alternate key `(CompanyId, MedicineId, Id)` to prove the line batch belongs to its medicine.
  - `Direction`, positive `Quantity`, `decimal(18,2) UnitCost`.
  - Immutable before/after balances and reserved balances.
  - `RowVersion rowversion NOT NULL`.
  - Unique `(CompanyId, TransactionId, LineNumber)`.

### Alterations

- `dbo.Batches`: adds unique alternate key `AK_Batches_CompanyId_MedicineId_Id`. This is additive and does not change existing data.

### Immutability guards

- `TRG_InventoryTransactions_ImmutablePosted` blocks UPDATE/DELETE of posted headers.
- `TRG_InventoryTransactionLines_ImmutablePosted` blocks UPDATE/DELETE of lines belonging to posted headers.
- Both triggers are created through `EXEC(N'...')` so the generated SQL remains valid inside one EF migration batch without SSMS-only `GO` separators.
- The migration sets `XACT_ABORT ON` so any preflight `THROW` rolls back the migration transaction.
- Corrections are implemented as new reversal transactions referencing the original header.

### Permission seed

New permissions and grants:

| Id | Code | Manager | Cashier | Storekeeper |
|---:|---|---|---|---|
| 23 | `inventory.transactions.view` | Yes | Yes | Yes |
| 24 | `inventory.transactions.post` | Yes | No | Yes |
| 25 | `inventory.transactions.adjust` | Yes | No | No |
| 26 | `inventory.transactions.reverse` | Yes | No | No |
| 27 | `inventory.reports.view` | Yes | No | Yes |

Administrator retains global-admin bypass. No existing permission or grant is changed.

## Data preservation and rollback limitations

- Existing `InventoryStocks` balances are preserved as-is. The migration deliberately does **not** create historical transactions for them because no honest source timestamps/users exist.
- Opening balances created after implementation are labeled as `OpeningStock` transactions with real user and timestamp.
- Rollback (`Down`) drops the three new tables, triggers, alternate key, and the five newly seeded permissions/grants. It does **not** restore any stock quantity changes made by transactions posted after migration; those are immutable business history and require audited reversals.
- Because the migration hard-blocks non-rehearsal targets, it is intentionally phase-scoped and must be revised before production deployment.

## Required backup and verification procedure before any future apply authorization

1. Run read-only `SELECT @@SERVERNAME, DB_NAME()` and confirm the rehearsal target.
2. Take a full backup of `MedicareWholesaleDB_Phase3A_Rehearsal` only.
3. Run `RESTORE VERIFYONLY WITH CHECKSUM` on that backup.
4. Re-run the preflight queries and record stock row count.
5. Apply only the generated SQL script in `docs/Phase7_InventoryLedger_Migration.sql`.
6. Verify migration history, table/constraint/trigger presence, permission grants, stock row count, and that protected databases were untouched.

## Verification completed without applying the migration

- `dotnet ef migrations has-pending-model-changes` returned: `No changes have been made to the model since the last migration.`
- Read-only rehearsal query returned:
  - `@@SERVERNAME = DESKTOP-M57J4EO\SQLEXPRESS`
  - `DB_NAME() = MedicareWholesaleDB_Phase3A_Rehearsal`
  - Migration count `7`, latest `20261213061208_Phase6InventoryFoundation`
  - Phase 7 permission count `0`
  - `InventoryTransactions`, `InventoryTransactionLines`, and `InventoryTransactionCounters` object IDs `NULL`
- Automated isolated tests: `12 passed, 0 failed, 0 skipped` using in-memory SQLite test data only. No protected or rehearsal database was used by the tests.
- Static write-boundary review found stock mutations only inside `InventoryTransactionService`; the dashboard `InventoryService` is read-only and no direct stock-edit command remains.

**Authorization to execute the migration has not been given; therefore it was not executed.**
