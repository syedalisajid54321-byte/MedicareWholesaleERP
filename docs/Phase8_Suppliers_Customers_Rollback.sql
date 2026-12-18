BEGIN TRANSACTION;

SET NOCOUNT ON;
SET XACT_ABORT ON;

-- Phase 8 rollback guard: destructive rollback is likewise rehearsal-only.
IF @@SERVERNAME <> N'DESKTOP-M57J4EO\SQLEXPRESS' OR DB_NAME() <> N'MedicareWholesaleDB_Phase3A_Rehearsal'
    THROW 58020, 'Phase 8 rollback may only target the authorized rehearsal database.', 1;


DROP TABLE [dbo].[CustomerAuditLogs];

DROP TABLE [dbo].[SupplierAuditLogs];

DROP TABLE [dbo].[Customers];

DROP TABLE [dbo].[Suppliers];

DELETE FROM [dbo].[RolePermissions]
WHERE [PermissionId] = 28 AND [RoleId] = 2;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[RolePermissions]
WHERE [PermissionId] = 29 AND [RoleId] = 2;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[RolePermissions]
WHERE [PermissionId] = 30 AND [RoleId] = 2;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[RolePermissions]
WHERE [PermissionId] = 31 AND [RoleId] = 2;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[RolePermissions]
WHERE [PermissionId] = 32 AND [RoleId] = 2;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[RolePermissions]
WHERE [PermissionId] = 33 AND [RoleId] = 2;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[RolePermissions]
WHERE [PermissionId] = 32 AND [RoleId] = 3;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[RolePermissions]
WHERE [PermissionId] = 28 AND [RoleId] = 4;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[RolePermissions]
WHERE [PermissionId] = 29 AND [RoleId] = 4;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[RolePermissions]
WHERE [PermissionId] = 30 AND [RoleId] = 4;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[RolePermissions]
WHERE [PermissionId] = 31 AND [RoleId] = 4;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[Permissions]
WHERE [Id] = 28;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[Permissions]
WHERE [Id] = 29;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[Permissions]
WHERE [Id] = 30;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[Permissions]
WHERE [Id] = 31;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[Permissions]
WHERE [Id] = 32;
SELECT @@ROWCOUNT;


DELETE FROM [dbo].[Permissions]
WHERE [Id] = 33;
SELECT @@ROWCOUNT;


DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'20261218093209_Phase8SuppliersAndCustomers';

COMMIT;
GO

