# Phase 8 Suppliers & Customers — Migration Review (NOT APPLIED)

## Status

Generated migration source: `20261218093209_Phase8SuppliersAndCustomers`
Generated apply script: `docs/Phase8_Suppliers_Customers_Migration.sql`
Generated rollback script: `docs/Phase8_Suppliers_Customers_Rollback.sql`
Read-only verification script: `docs/Phase8_Suppliers_Customers_Verification.sql`

**This migration has not been applied. No Phase 8 schema or permission write has been performed.**
The rehearsal database remains at 8 migrations with latest `20261215175442_Phase7InventoryLedger`.

## Target verification performed (read-only)

- Server: `DESKTOP-M57J4EO\SQLEXPRESS`
- Database: `MedicareWholesaleDB_Phase3A_Rehearsal`
- `@@SERVERNAME` and `DB_NAME()` were verified before every database operation.
- Protected databases `MedicareWholesaleDB` and `MedicareWholesaleDB_RestoreTest` were not accessed.
- Migration history: 8 records; latest `20261215175442_Phase7InventoryLedger`.
- Phase 7 markers before Phase 8: 3 tables, 13 indexes, 10 foreign keys, 12 check constraints, 2 triggers.
- Existing permissions: 27 rows; existing role grants: 48 rows; companies: 1; users: 2; stock/transaction rows: 0.
- Phase 8 object IDs were `NULL`; permission IDs 28–33 and their codes were absent; no Phase 8 role grants existed.

## Rehearsal backup created and verified

- Backup file: `C:\MedicareWholesale\DB_Backups\MedicareWholesaleDB_Phase3A_Rehearsal_BeforePhase8_20261218_013031.bak`
- Size: 7,196,672 bytes
- SHA-256: `F28FC5438B20A038881D4FA7E249343CCF45F2F05186B44B5B1C08DE029651B4`
- `BACKUP DATABASE ... WITH INIT, CHECKSUM` completed successfully.
- `RESTORE VERIFYONLY ... WITH CHECKSUM` returned: `The backup set on file 1 is valid.`
- Backup guard required the authorized rehearsal server and database name before writing.

## Preflight checks embedded in migration/script

The migration aborts before schema changes when:

- `@@SERVERNAME` or `DB_NAME()` is not the authorized rehearsal target.
- Any of the four Phase 8 tables already exists.
- Permission IDs 28–33 are already in use.
- Any Phase 8 permission code already exists.
- Expected Phase 4B roles are missing.
- Role grants for permissions 28–33 already exist.
- The Phase 7 migration history marker is missing.
- Any Phase 7 ledger table is missing.

A temporary baseline captures Phase 7 object-marker counts and pre-existing business row counts before schema changes. Postchecks compare them before commit so the apply is proveably schema-only with respect to Phase 1–7 data and ledger structure.

## Expected schema changes

### New company-owned supplier master

- `dbo.Suppliers`
  - `SupplierId int IDENTITY` PK; alternate key `(CompanyId, SupplierId)`.
  - FK `FK_Suppliers_Companies_CompanyId` with `ON DELETE NO ACTION`.
  - Unique index `UX_Suppliers_CompanyId_NormalizedName`: duplicate names are rejected per company after trim + invariant uppercase normalization.
  - Indexes on `CompanyId` and `Name`.
  - `decimal(18,2)` opening, transaction-derived, and current balances.
  - Check constraints: non-empty name, non-negative opening balance, non-negative transaction balance, and `CurrentBalance = OpeningBalance + TransactionBalance`.
  - `rowversion`, UTC `CreatedAt`, nullable `UpdatedAt`, and `IsActive`.

### New global customer master

- `dbo.Customers`
  - `CustomerId int IDENTITY` PK; no company column by design.
  - One customer account is shared across companies.
  - Unique index `UX_Customers_NormalizedName` enforces one normalized identity globally.
  - Index on `Name`.
  - `decimal(18,2)` opening, transaction-derived, current balance, and credit limit.
  - Check constraints: non-empty name, non-negative opening balance, non-negative transaction balance, current-balance consistency, and non-negative credit limit.
  - `rowversion`, UTC `CreatedAt`, nullable `UpdatedAt`, and `IsActive`.

### New append-only audit logs

- `dbo.SupplierAuditLogs`
  - `Id bigint IDENTITY` PK, supplier FK with `ON DELETE NO ACTION`, UTC occurrence time, actor id/name, action, and details.
  - Index `(SupplierId, OccurredAtUtc)`.

- `dbo.CustomerAuditLogs`
  - `Id bigint IDENTITY` PK, customer FK with `ON DELETE NO ACTION`, UTC occurrence time, actor id/name, action, and details.
  - Index `(CustomerId, OccurredAtUtc)`.

No existing table, column, constraint, trigger, or row is altered. No purchasing or sales transaction tables are created. No transaction-derived balance is seeded or backfilled.

## Permission seed

Existing `customers.view` (13) and `customers.create` (14) are reused. New unused IDs are 28–33.

| Id | Code | Manager | Cashier | Storekeeper |
|---:|---|---|---|---|
| 28 | `suppliers.view` | Granted | No | Granted |
| 29 | `suppliers.create` | Granted | No | Granted |
| 30 | `suppliers.edit` | Granted | No | Granted |
| 31 | `suppliers.deactivate` | Granted | No | Granted |
| 32 | `customers.edit` | Granted | Granted | No |
| 33 | `customers.deactivate` | Granted | No | No |

Administrator retains global-admin bypass. No existing permission or grant is changed. Services recheck global permissions and database-backed active-company access on every call.

## Application safety rules represented by the schema and services

- Suppliers are company-scoped; customers are global identities with per-call company-access checks.
- Updates require a current rowversion; stale updates are rejected.
- Opening balance is accepted only at creation. Edit requests cannot rewrite opening balance, transaction balance, or current balance.
- Current balance is system-derived as opening plus transaction-derived balance; Phase 8 posts no transactions, so transaction balance starts at zero.
- Deactivation is a state change, never a delete. A supplier or customer with a non-zero current balance cannot be deactivated.
- Audit rows are appended in the same transaction as the master-data change.

## Data preservation and rollback limitations

- The apply script is schema-only for Phase 8; it creates new empty master/audit tables and six permission rows plus eleven role grants.
- Rollback drops the four new tables and removes only the six Phase 8 permissions and eleven Phase 8 grants.
- Rollback cannot undo supplier/customer or audit rows created after migration; those must be handled as business data under a separate approved procedure.
- The migration hard-blocks non-rehearsal targets and must be revised before any production deployment.

## Required procedure before any future apply authorization

1. Re-run `docs/Phase8_Suppliers_Customers_Verification.sql` and confirm the rehearsal identity and pre-state.
2. Take and verify a fresh rehearsal-only backup.
3. Apply `docs/Phase8_Suppliers_Customers_Migration.sql` exactly once.
4. Re-run the verification script.
5. Confirm migration history contains 9 records with latest `20261218093209_Phase8SuppliersAndCustomers`.
6. Confirm Phase 7 markers remain 3 tables, 13 indexes, 10 FKs, 12 checks, and 2 triggers.
7. Confirm permissions 28–33 and exactly 11 role grants exist.
8. Confirm all four new tables are empty immediately after schema creation.
9. Do not touch protected databases.

## Verification completed without applying the migration

- `dotnet build MedicareWholesale.slnx --configuration Debug`: `0 Error(s)`, 4 pre-existing NuGet `NU1903` warnings.
- `dotnet test MedicareWholesale.slnx --configuration Debug`: `Passed: 40, Failed: 0, Skipped: 0`.
- `dotnet ef migrations has-pending-model-changes`: `No changes have been made to the model since the last migration.`
- XAML static resource audit: all Phase 8 resource keys resolve in the restored original `ModuleStyles.xaml`.
- Read-only rehearsal queries confirmed the pre-migration state listed above.

**Authorization to execute the Phase 8 migration has not been given; therefore it was not executed.**
