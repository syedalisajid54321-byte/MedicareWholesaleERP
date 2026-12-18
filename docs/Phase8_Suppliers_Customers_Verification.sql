SET NOCOUNT ON;

-- Read-only verification script for the authorized rehearsal target.
-- This script never writes, backs up, restores, or applies a migration.
IF @@SERVERNAME <> N'DESKTOP-M57J4EO\SQLEXPRESS' OR DB_NAME() <> N'MedicareWholesaleDB_Phase3A_Rehearsal'
    THROW 58090, 'Verification may only run against the authorized rehearsal database.', 1;

SELECT @@SERVERNAME AS ServerName, DB_NAME() AS DatabaseName;

SELECT COUNT(*) AS MigrationCount, MAX(MigrationId) AS LatestMigration
FROM dbo.__EFMigrationsHistory;

SELECT
    OBJECT_ID(N'dbo.Suppliers', N'U') AS Suppliers,
    OBJECT_ID(N'dbo.Customers', N'U') AS Customers,
    OBJECT_ID(N'dbo.SupplierAuditLogs', N'U') AS SupplierAuditLogs,
    OBJECT_ID(N'dbo.CustomerAuditLogs', N'U') AS CustomerAuditLogs;

SELECT [name] AS [TableName]
FROM sys.objects
WHERE [type] = N'U'
  AND [name] IN (N'Suppliers', N'Customers', N'SupplierAuditLogs', N'CustomerAuditLogs')
ORDER BY [name];

SELECT OBJECT_NAME([parent_object_id]) AS [Table], [name] AS [CheckConstraint]
FROM sys.check_constraints
WHERE [parent_object_id] IN (
    OBJECT_ID(N'dbo.Suppliers', N'U'),
    OBJECT_ID(N'dbo.Customers', N'U'))
ORDER BY [Table], [CheckConstraint];

SELECT [name] AS [ForeignKey], OBJECT_NAME([parent_object_id]) AS [Table],
       OBJECT_NAME([referenced_object_id]) AS [ReferencedTable]
FROM sys.foreign_keys
WHERE [parent_object_id] IN (
    OBJECT_ID(N'dbo.Suppliers', N'U'),
    OBJECT_ID(N'dbo.SupplierAuditLogs', N'U'),
    OBJECT_ID(N'dbo.CustomerAuditLogs', N'U'))
ORDER BY [Table], [ForeignKey];

SELECT OBJECT_NAME([object_id]) AS [Table], [name] AS [Index], [is_unique] AS IsUnique
FROM sys.indexes
WHERE [object_id] IN (
    OBJECT_ID(N'dbo.Suppliers', N'U'),
    OBJECT_ID(N'dbo.Customers', N'U'),
    OBJECT_ID(N'dbo.SupplierAuditLogs', N'U'),
    OBJECT_ID(N'dbo.CustomerAuditLogs', N'U'))
  AND [name] IS NOT NULL
ORDER BY [Table], [Index];

SELECT Id, Code, Name, Description
FROM dbo.Permissions
WHERE Id BETWEEN 28 AND 33
ORDER BY Id;

SELECT r.[Name] AS Role, p.Id AS PermissionId, p.Code AS PermissionCode
FROM dbo.RolePermissions rp
INNER JOIN dbo.Roles r ON r.Id = rp.RoleId
INNER JOIN dbo.Permissions p ON p.Id = rp.PermissionId
WHERE rp.PermissionId BETWEEN 28 AND 33
ORDER BY r.Id, p.Id;

-- Row counts for Phase 8 tables are read from catalog DMVs so this script is
-- safe to run both before the tables exist and after the migration is applied.
SELECT
    (SELECT COUNT(*) FROM dbo.Permissions) AS PermissionCount,
    (SELECT COUNT(*) FROM dbo.RolePermissions) AS RolePermissionCount,
    ISNULL((SELECT SUM([row_count]) FROM sys.dm_db_partition_stats
            WHERE [object_id] = OBJECT_ID(N'dbo.Suppliers', N'U')
              AND [index_id] IN (0, 1)), 0) AS SupplierCount,
    ISNULL((SELECT SUM([row_count]) FROM sys.dm_db_partition_stats
            WHERE [object_id] = OBJECT_ID(N'dbo.Customers', N'U')
              AND [index_id] IN (0, 1)), 0) AS CustomerCount,
    ISNULL((SELECT SUM([row_count]) FROM sys.dm_db_partition_stats
            WHERE [object_id] = OBJECT_ID(N'dbo.SupplierAuditLogs', N'U')
              AND [index_id] IN (0, 1)), 0) AS SupplierAuditCount,
    ISNULL((SELECT SUM([row_count]) FROM sys.dm_db_partition_stats
            WHERE [object_id] = OBJECT_ID(N'dbo.CustomerAuditLogs', N'U')
              AND [index_id] IN (0, 1)), 0) AS CustomerAuditCount;

-- Phase 7 markers must remain unchanged: 3 tables, 13 indexes, 10 FKs, 12 checks, 2 triggers.
SELECT
    (SELECT COUNT(*) FROM sys.objects WHERE [type] = N'U' AND [object_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U'))) AS Phase7Tables,
    (SELECT COUNT(*) FROM sys.indexes WHERE [object_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U'))) AS Phase7Indexes,
    (SELECT COUNT(*) FROM sys.foreign_keys WHERE [parent_object_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U'))) AS Phase7ForeignKeys,
    (SELECT COUNT(*) FROM sys.check_constraints WHERE [parent_object_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U'))) AS Phase7Checks,
    (SELECT COUNT(*) FROM sys.triggers WHERE [parent_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'))) AS Phase7Triggers;
