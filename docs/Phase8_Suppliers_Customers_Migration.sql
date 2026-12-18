BEGIN TRANSACTION;

SET NOCOUNT ON;
SET XACT_ABORT ON;

-- Phase 8 preflight: abort unless this is the explicitly authorized rehearsal target.
IF @@SERVERNAME <> N'DESKTOP-M57J4EO\SQLEXPRESS' OR DB_NAME() <> N'MedicareWholesaleDB_Phase3A_Rehearsal'
    THROW 58000, 'Phase 8 may only be applied to the authorized rehearsal database.', 1;

IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NOT NULL
    OR OBJECT_ID(N'dbo.Customers', N'U') IS NOT NULL
    OR OBJECT_ID(N'dbo.SupplierAuditLogs', N'U') IS NOT NULL
    OR OBJECT_ID(N'dbo.CustomerAuditLogs', N'U') IS NOT NULL
    THROW 58001, 'Phase 8 supplier/customer tables already exist.', 1;

IF EXISTS (SELECT 1 FROM dbo.Permissions WHERE Id BETWEEN 28 AND 33)
    THROW 58002, 'Phase 8 permission IDs 28-33 are already in use.', 1;

IF EXISTS (SELECT 1 FROM dbo.Permissions WHERE Code IN (
    N'suppliers.view', N'suppliers.create', N'suppliers.edit', N'suppliers.deactivate',
    N'customers.edit', N'customers.deactivate'))
    THROW 58003, 'Phase 8 permission codes already exist.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = 2 AND Name = N'Manager')
    OR NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = 3 AND Name = N'Cashier')
    OR NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = 4 AND Name = N'Storekeeper')
    THROW 58004, 'Expected Phase 4B role seed was not found.', 1;

IF EXISTS (SELECT 1 FROM dbo.RolePermissions WHERE PermissionId BETWEEN 28 AND 33)
    THROW 58005, 'Phase 8 role grants already exist.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId = N'20261215175442_Phase7InventoryLedger')
    THROW 58006, 'Phase 7 migration history marker is missing.', 1;

IF OBJECT_ID(N'dbo.InventoryTransactions', N'U') IS NULL
    OR OBJECT_ID(N'dbo.InventoryTransactionLines', N'U') IS NULL
    OR OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U') IS NULL
    THROW 58007, 'Phase 7 inventory ledger tables are missing.', 1;

IF OBJECT_ID(N'tempdb..#Phase8Baseline') IS NOT NULL
    DROP TABLE #Phase8Baseline;
CREATE TABLE #Phase8Baseline
(
    Phase7Tables int NOT NULL,
    Phase7Indexes int NOT NULL,
    Phase7ForeignKeys int NOT NULL,
    Phase7Checks int NOT NULL,
    Phase7Triggers int NOT NULL,
    CompanyCount int NOT NULL,
    UserCount int NOT NULL,
    PermissionCount int NOT NULL,
    RolePermissionCount int NOT NULL,
    StockCount int NOT NULL,
    TransactionCount int NOT NULL,
    TransactionLineCount int NOT NULL
);
INSERT INTO #Phase8Baseline (
    Phase7Tables, Phase7Indexes, Phase7ForeignKeys, Phase7Checks, Phase7Triggers,
    CompanyCount, UserCount, PermissionCount, RolePermissionCount,
    StockCount, TransactionCount, TransactionLineCount)
SELECT
    (SELECT COUNT(*) FROM sys.objects WHERE [type] = N'U' AND [object_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U'))),
    (SELECT COUNT(*) FROM sys.indexes WHERE [object_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U'))),
    (SELECT COUNT(*) FROM sys.foreign_keys WHERE [parent_object_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U'))),
    (SELECT COUNT(*) FROM sys.check_constraints WHERE [parent_object_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U'))),
    (SELECT COUNT(*) FROM sys.triggers WHERE [parent_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'))),
    (SELECT COUNT(*) FROM dbo.Companies),
    (SELECT COUNT(*) FROM dbo.Users),
    (SELECT COUNT(*) FROM dbo.Permissions),
    (SELECT COUNT(*) FROM dbo.RolePermissions),
    (SELECT COUNT(*) FROM dbo.InventoryStocks),
    (SELECT COUNT(*) FROM dbo.InventoryTransactions),
    (SELECT COUNT(*) FROM dbo.InventoryTransactionLines);


CREATE TABLE [dbo].[Customers] (
    [CustomerId] int NOT NULL IDENTITY,
    [Name] nvarchar(200) NOT NULL,
    [NormalizedName] nvarchar(200) NOT NULL,
    [ContactPerson] nvarchar(150) NULL,
    [Phone] nvarchar(30) NULL,
    [AlternativePhone] nvarchar(30) NULL,
    [Email] nvarchar(150) NULL,
    [Address] nvarchar(300) NULL,
    [City] nvarchar(100) NULL,
    [Country] nvarchar(100) NULL,
    [OpeningBalance] decimal(18,2) NOT NULL DEFAULT 0.0,
    [TransactionBalance] decimal(18,2) NOT NULL DEFAULT 0.0,
    [CurrentBalance] decimal(18,2) NOT NULL DEFAULT 0.0,
    [CreditLimit] decimal(18,2) NOT NULL DEFAULT 0.0,
    [Notes] nvarchar(1000) NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedAt] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
    [UpdatedAt] datetime2(3) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_Customers] PRIMARY KEY ([CustomerId]),
    CONSTRAINT [CK_Customers_CreditLimit_NonNegative] CHECK ([CreditLimit] >= 0),
    CONSTRAINT [CK_Customers_CurrentBalance_Consistent] CHECK ([CurrentBalance] = [OpeningBalance] + [TransactionBalance]),
    CONSTRAINT [CK_Customers_Name_NotEmpty] CHECK (LEN(LTRIM(RTRIM([Name]))) > 0),
    CONSTRAINT [CK_Customers_OpeningBalance_NonNegative] CHECK ([OpeningBalance] >= 0),
    CONSTRAINT [CK_Customers_TransactionBalance_NonNegative] CHECK ([TransactionBalance] >= 0)
);

CREATE TABLE [dbo].[Suppliers] (
    [SupplierId] int NOT NULL IDENTITY,
    [CompanyId] int NOT NULL,
    [Name] nvarchar(200) NOT NULL,
    [NormalizedName] nvarchar(200) NOT NULL,
    [ContactPerson] nvarchar(150) NULL,
    [Phone] nvarchar(30) NULL,
    [AlternativePhone] nvarchar(30) NULL,
    [Email] nvarchar(150) NULL,
    [Address] nvarchar(300) NULL,
    [City] nvarchar(100) NULL,
    [Country] nvarchar(100) NULL,
    [OpeningBalance] decimal(18,2) NOT NULL DEFAULT 0.0,
    [TransactionBalance] decimal(18,2) NOT NULL DEFAULT 0.0,
    [CurrentBalance] decimal(18,2) NOT NULL DEFAULT 0.0,
    [Notes] nvarchar(1000) NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedAt] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
    [UpdatedAt] datetime2(3) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_Suppliers] PRIMARY KEY ([SupplierId]),
    CONSTRAINT [AK_Suppliers_CompanyId_SupplierId] UNIQUE ([CompanyId], [SupplierId]),
    CONSTRAINT [CK_Suppliers_CurrentBalance_Consistent] CHECK ([CurrentBalance] = [OpeningBalance] + [TransactionBalance]),
    CONSTRAINT [CK_Suppliers_Name_NotEmpty] CHECK (LEN(LTRIM(RTRIM([Name]))) > 0),
    CONSTRAINT [CK_Suppliers_OpeningBalance_NonNegative] CHECK ([OpeningBalance] >= 0),
    CONSTRAINT [CK_Suppliers_TransactionBalance_NonNegative] CHECK ([TransactionBalance] >= 0),
    CONSTRAINT [FK_Suppliers_Companies_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [dbo].[Companies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[CustomerAuditLogs] (
    [Id] bigint NOT NULL IDENTITY,
    [CustomerId] int NOT NULL,
    [Action] nvarchar(30) NOT NULL,
    [OccurredAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
    [ChangedByUserId] int NULL,
    [ChangedByUsername] nvarchar(100) NOT NULL,
    [Details] nvarchar(2000) NOT NULL,
    CONSTRAINT [PK_CustomerAuditLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CustomerAuditLogs_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [dbo].[Customers] ([CustomerId]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[SupplierAuditLogs] (
    [Id] bigint NOT NULL IDENTITY,
    [SupplierId] int NOT NULL,
    [Action] nvarchar(30) NOT NULL,
    [OccurredAtUtc] datetime2(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
    [ChangedByUserId] int NULL,
    [ChangedByUsername] nvarchar(100) NOT NULL,
    [Details] nvarchar(2000) NOT NULL,
    CONSTRAINT [PK_SupplierAuditLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SupplierAuditLogs_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [dbo].[Suppliers] ([SupplierId]) ON DELETE NO ACTION
);

IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Name') AND [object_id] = OBJECT_ID(N'[dbo].[Permissions]'))
    SET IDENTITY_INSERT [dbo].[Permissions] ON;
INSERT INTO [dbo].[Permissions] ([Id], [Code], [Description], [Name])
VALUES (28, N'suppliers.view', N'View Suppliers', N'View Suppliers'),
(29, N'suppliers.create', N'Create Suppliers', N'Create Suppliers'),
(30, N'suppliers.edit', N'Edit Suppliers', N'Edit Suppliers'),
(31, N'suppliers.deactivate', N'Activate / Deactivate Suppliers', N'Activate / Deactivate Suppliers'),
(32, N'customers.edit', N'Edit Customers', N'Edit Customers'),
(33, N'customers.deactivate', N'Activate / Deactivate Customers', N'Activate / Deactivate Customers');
IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Name') AND [object_id] = OBJECT_ID(N'[dbo].[Permissions]'))
    SET IDENTITY_INSERT [dbo].[Permissions] OFF;

IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[dbo].[RolePermissions]'))
    SET IDENTITY_INSERT [dbo].[RolePermissions] ON;
INSERT INTO [dbo].[RolePermissions] ([PermissionId], [RoleId])
VALUES (28, 2),
(29, 2),
(30, 2),
(31, 2),
(32, 2),
(33, 2),
(32, 3),
(28, 4),
(29, 4),
(30, 4),
(31, 4);
IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[dbo].[RolePermissions]'))
    SET IDENTITY_INSERT [dbo].[RolePermissions] OFF;

CREATE INDEX [IX_CustomerAuditLogs_CustomerId_OccurredAtUtc] ON [dbo].[CustomerAuditLogs] ([CustomerId], [OccurredAtUtc]);

CREATE INDEX [IX_Customers_Name] ON [dbo].[Customers] ([Name]);

CREATE UNIQUE INDEX [UX_Customers_NormalizedName] ON [dbo].[Customers] ([NormalizedName]);

CREATE INDEX [IX_SupplierAuditLogs_SupplierId_OccurredAtUtc] ON [dbo].[SupplierAuditLogs] ([SupplierId], [OccurredAtUtc]);

CREATE INDEX [IX_Suppliers_CompanyId] ON [dbo].[Suppliers] ([CompanyId]);

CREATE INDEX [IX_Suppliers_Name] ON [dbo].[Suppliers] ([Name]);

CREATE UNIQUE INDEX [UX_Suppliers_CompanyId_NormalizedName] ON [dbo].[Suppliers] ([CompanyId], [NormalizedName]);


-- Phase 8 postcheck: schema-only change; all pre-existing data and Phase 7 markers must be untouched.
IF (SELECT Phase7Tables FROM #Phase8Baseline) <> (SELECT COUNT(*) FROM sys.objects WHERE [type] = N'U' AND [object_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U')))
    OR (SELECT Phase7Indexes FROM #Phase8Baseline) <> (SELECT COUNT(*) FROM sys.indexes WHERE [object_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U')))
    OR (SELECT Phase7ForeignKeys FROM #Phase8Baseline) <> (SELECT COUNT(*) FROM sys.foreign_keys WHERE [parent_object_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U')))
    OR (SELECT Phase7Checks FROM #Phase8Baseline) <> (SELECT COUNT(*) FROM sys.check_constraints WHERE [parent_object_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U')))
    OR (SELECT Phase7Triggers FROM #Phase8Baseline) <> (SELECT COUNT(*) FROM sys.triggers WHERE [parent_id] IN (
        OBJECT_ID(N'dbo.InventoryTransactions', N'U'),
        OBJECT_ID(N'dbo.InventoryTransactionLines', N'U')))
    THROW 58010, 'Phase 7 schema markers changed during Phase 8.', 1;

IF (SELECT CompanyCount FROM #Phase8Baseline) <> (SELECT COUNT(*) FROM dbo.Companies)
    OR (SELECT UserCount FROM #Phase8Baseline) <> (SELECT COUNT(*) FROM dbo.Users)
    OR (SELECT StockCount FROM #Phase8Baseline) <> (SELECT COUNT(*) FROM dbo.InventoryStocks)
    OR (SELECT TransactionCount FROM #Phase8Baseline) <> (SELECT COUNT(*) FROM dbo.InventoryTransactions)
    OR (SELECT TransactionLineCount FROM #Phase8Baseline) <> (SELECT COUNT(*) FROM dbo.InventoryTransactionLines)
    THROW 58011, 'Phase 8 did not preserve pre-existing business data.', 1;

IF (SELECT PermissionCount FROM #Phase8Baseline) + 6 <> (SELECT COUNT(*) FROM dbo.Permissions)
    OR (SELECT RolePermissionCount FROM #Phase8Baseline) + 11 <> (SELECT COUNT(*) FROM dbo.RolePermissions)
    THROW 58012, 'Phase 8 permission seed counts are unexpected.', 1;

IF (SELECT COUNT(*) FROM dbo.Permissions WHERE Id BETWEEN 28 AND 33) <> 6
    OR EXISTS (SELECT 1 FROM dbo.Permissions WHERE Id BETWEEN 28 AND 33 AND Code NOT IN (
        N'suppliers.view', N'suppliers.create', N'suppliers.edit', N'suppliers.deactivate',
        N'customers.edit', N'customers.deactivate'))
    OR (SELECT COUNT(*) FROM dbo.RolePermissions WHERE PermissionId BETWEEN 28 AND 33) <> 11
    THROW 58013, 'Phase 8 permission codes or grants are unexpected.', 1;

IF OBJECT_ID(N'dbo.Suppliers', N'U') IS NULL
    OR OBJECT_ID(N'dbo.Customers', N'U') IS NULL
    OR OBJECT_ID(N'dbo.SupplierAuditLogs', N'U') IS NULL
    OR OBJECT_ID(N'dbo.CustomerAuditLogs', N'U') IS NULL
    THROW 58014, 'A Phase 8 table is missing after migration.', 1;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_Suppliers_CompanyId_NormalizedName' AND [object_id] = OBJECT_ID(N'dbo.Suppliers', N'U'))
    OR NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_Customers_NormalizedName' AND [object_id] = OBJECT_ID(N'dbo.Customers', N'U'))
    OR NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [name] = N'FK_Suppliers_Companies_CompanyId')
    OR NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [name] = N'FK_SupplierAuditLogs_Suppliers_SupplierId')
    OR NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [name] = N'FK_CustomerAuditLogs_Customers_CustomerId')
    THROW 58015, 'Phase 8 uniqueness or ownership constraints are missing.', 1;

IF (SELECT COUNT(*) FROM dbo.Suppliers) <> 0
    OR (SELECT COUNT(*) FROM dbo.Customers) <> 0
    OR (SELECT COUNT(*) FROM dbo.SupplierAuditLogs) <> 0
    OR (SELECT COUNT(*) FROM dbo.CustomerAuditLogs) <> 0
    THROW 58016, 'Phase 8 schema-only migration unexpectedly created master data.', 1;

DROP TABLE #Phase8Baseline;


INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261218093209_Phase8SuppliersAndCustomers', N'10.0.10');

COMMIT;
GO

