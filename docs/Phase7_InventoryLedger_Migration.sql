BEGIN TRANSACTION;

SET NOCOUNT ON;
SET XACT_ABORT ON;

-- Phase 7 preflight: abort unless this is the explicitly authorized rehearsal target.
IF @@SERVERNAME <> N'DESKTOP-M57J4EO\SQLEXPRESS' OR DB_NAME() <> N'MedicareWholesaleDB_Phase3A_Rehearsal'
    THROW 57000, 'Phase 7 may only be applied to the authorized rehearsal database.', 1;

IF OBJECT_ID(N'dbo.InventoryTransactions', N'U') IS NOT NULL
   OR OBJECT_ID(N'dbo.InventoryTransactionLines', N'U') IS NOT NULL
   OR OBJECT_ID(N'dbo.InventoryTransactionCounters', N'U') IS NOT NULL
    THROW 57001, 'Phase 7 inventory ledger tables already exist.', 1;

IF EXISTS (SELECT 1 FROM dbo.Permissions WHERE Id BETWEEN 23 AND 27)
    THROW 57002, 'Phase 7 permission IDs 23-27 are already in use.', 1;

IF EXISTS (SELECT 1 FROM dbo.Permissions WHERE Code IN (
    N'inventory.transactions.view', N'inventory.transactions.post',
    N'inventory.transactions.adjust', N'inventory.transactions.reverse',
    N'inventory.reports.view'))
    THROW 57003, 'Phase 7 permission codes already exist.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = 2 AND Name = N'Manager')
   OR NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = 3 AND Name = N'Cashier')
   OR NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = 4 AND Name = N'Storekeeper')
    THROW 57004, 'Expected Phase 4B role seed was not found.', 1;

IF EXISTS (SELECT 1 FROM dbo.RolePermissions WHERE PermissionId BETWEEN 23 AND 27)
    THROW 57005, 'Phase 7 role grants already exist.', 1;

IF OBJECT_ID(N'tempdb..#Phase7StockBaseline') IS NOT NULL
    DROP TABLE #Phase7StockBaseline;
CREATE TABLE #Phase7StockBaseline (StockCount int NOT NULL);
INSERT INTO #Phase7StockBaseline (StockCount)
SELECT COUNT(*) FROM dbo.InventoryStocks;


ALTER TABLE [dbo].[Batches] ADD CONSTRAINT [AK_Batches_CompanyId_MedicineId_Id] UNIQUE ([CompanyId], [MedicineId], [Id]);

CREATE TABLE [dbo].[InventoryTransactionCounters] (
    [CompanyId] int NOT NULL,
    [DateKey] nvarchar(8) NOT NULL,
    [NextValue] int NOT NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_InventoryTransactionCounters] PRIMARY KEY ([CompanyId], [DateKey]),
    CONSTRAINT [CK_InventoryTransactionCounters_DateKey_NotEmpty] CHECK (LEN(LTRIM(RTRIM([DateKey]))) > 0),
    CONSTRAINT [CK_InventoryTransactionCounters_NextValue_Positive] CHECK ([NextValue] > 0),
    CONSTRAINT [FK_InventoryTransactionCounters_Companies_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [dbo].[Companies] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[InventoryTransactions] (
    [Id] bigint NOT NULL IDENTITY,
    [CompanyId] int NOT NULL,
    [TransactionNumber] nvarchar(60) NOT NULL,
    [TransactionType] int NOT NULL,
    [Status] int NOT NULL,
    [TransactionDateUtc] datetime2(3) NOT NULL,
    [Reference] nvarchar(200) NULL,
    [Reason] nvarchar(1000) NULL,
    [CreatedByUserId] int NULL,
    [CreatedAtUtc] datetime2(3) NOT NULL,
    [PostedByUserId] int NULL,
    [PostedAtUtc] datetime2(3) NULL,
    [ReversalOfCompanyId] int NULL,
    [ReversalOfTransactionId] bigint NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_InventoryTransactions] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_InventoryTransactions_CompanyId_Id] UNIQUE ([CompanyId], [Id]),
    CONSTRAINT [CK_InventoryTransactions_Number_NotEmpty] CHECK (LEN(LTRIM(RTRIM([TransactionNumber]))) > 0),
    CONSTRAINT [CK_InventoryTransactions_PostedAudit] CHECK ([Status] <> 1 OR ([PostedByUserId] IS NOT NULL AND [PostedAtUtc] IS NOT NULL)),
    CONSTRAINT [CK_InventoryTransactions_Status_Range] CHECK ([Status] BETWEEN 0 AND 2),
    CONSTRAINT [CK_InventoryTransactions_Type_Range] CHECK ([TransactionType] BETWEEN 0 AND 5),
    CONSTRAINT [FK_InventoryTransactions_Companies_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [dbo].[Companies] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_InventoryTransactions_OriginalTransaction] FOREIGN KEY ([ReversalOfCompanyId], [ReversalOfTransactionId]) REFERENCES [dbo].[InventoryTransactions] ([CompanyId], [Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_InventoryTransactions_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_InventoryTransactions_Users_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [dbo].[Users] ([Id]) ON DELETE NO ACTION
);

CREATE TABLE [dbo].[InventoryTransactionLines] (
    [Id] bigint NOT NULL IDENTITY,
    [CompanyId] int NOT NULL,
    [TransactionId] bigint NOT NULL,
    [LineNumber] int NOT NULL,
    [WarehouseId] int NOT NULL,
    [MedicineId] int NOT NULL,
    [BatchId] int NOT NULL,
    [Direction] int NOT NULL,
    [Quantity] int NOT NULL,
    [UnitCost] decimal(18,2) NOT NULL,
    [QuantityBefore] int NOT NULL,
    [QuantityAfter] int NOT NULL,
    [ReservedQuantityBefore] int NOT NULL,
    [ReservedQuantityAfter] int NOT NULL,
    [Reference] nvarchar(200) NULL,
    [Reason] nvarchar(1000) NULL,
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_InventoryTransactionLines] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_InventoryTransactionLines_After_NonNegative] CHECK ([QuantityAfter] >= 0 AND [ReservedQuantityAfter] >= 0),
    CONSTRAINT [CK_InventoryTransactionLines_After_ReservedValid] CHECK ([ReservedQuantityAfter] <= [QuantityAfter]),
    CONSTRAINT [CK_InventoryTransactionLines_Before_NonNegative] CHECK ([QuantityBefore] >= 0 AND [ReservedQuantityBefore] >= 0),
    CONSTRAINT [CK_InventoryTransactionLines_Direction_Range] CHECK ([Direction] BETWEEN 0 AND 1),
    CONSTRAINT [CK_InventoryTransactionLines_Quantity_Positive] CHECK ([Quantity] > 0),
    CONSTRAINT [CK_InventoryTransactionLines_UnitCost_NonNegative] CHECK ([UnitCost] >= 0),
    CONSTRAINT [FK_InventoryTransactionLines_Batches_CompanyId_MedicineId_BatchId] FOREIGN KEY ([CompanyId], [MedicineId], [BatchId]) REFERENCES [dbo].[Batches] ([CompanyId], [MedicineId], [Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_InventoryTransactionLines_Companies_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [dbo].[Companies] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_InventoryTransactionLines_Medicines_CompanyId_MedicineId] FOREIGN KEY ([CompanyId], [MedicineId]) REFERENCES [dbo].[Medicines] ([CompanyId], [MedicineId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_InventoryTransactionLines_Transactions_CompanyId_TransactionId] FOREIGN KEY ([CompanyId], [TransactionId]) REFERENCES [dbo].[InventoryTransactions] ([CompanyId], [Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_InventoryTransactionLines_Warehouses_CompanyId_WarehouseId] FOREIGN KEY ([CompanyId], [WarehouseId]) REFERENCES [dbo].[Warehouses] ([CompanyId], [Id]) ON DELETE NO ACTION
);

IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Name') AND [object_id] = OBJECT_ID(N'[dbo].[Permissions]'))
    SET IDENTITY_INSERT [dbo].[Permissions] ON;
INSERT INTO [dbo].[Permissions] ([Id], [Code], [Description], [Name])
VALUES (23, N'inventory.transactions.view', N'View Inventory Transactions', N'View Inventory Transactions'),
(24, N'inventory.transactions.post', N'Post Inventory Transactions', N'Post Inventory Transactions'),
(25, N'inventory.transactions.adjust', N'Adjust Inventory Stock', N'Adjust Inventory Stock'),
(26, N'inventory.transactions.reverse', N'Reverse Inventory Transactions', N'Reverse Inventory Transactions'),
(27, N'inventory.reports.view', N'View Inventory Reports', N'View Inventory Reports');
IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Name') AND [object_id] = OBJECT_ID(N'[dbo].[Permissions]'))
    SET IDENTITY_INSERT [dbo].[Permissions] OFF;

IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[dbo].[RolePermissions]'))
    SET IDENTITY_INSERT [dbo].[RolePermissions] ON;
INSERT INTO [dbo].[RolePermissions] ([PermissionId], [RoleId])
VALUES (23, 2),
(24, 2),
(25, 2),
(26, 2),
(27, 2),
(23, 3),
(23, 4),
(24, 4),
(27, 4);
IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[dbo].[RolePermissions]'))
    SET IDENTITY_INSERT [dbo].[RolePermissions] OFF;

CREATE INDEX [IX_InventoryTransactionLines_Company_Medicine_Batch] ON [dbo].[InventoryTransactionLines] ([CompanyId], [MedicineId], [BatchId]);

CREATE INDEX [IX_InventoryTransactionLines_Company_Warehouse_Batch] ON [dbo].[InventoryTransactionLines] ([CompanyId], [WarehouseId], [BatchId]);

CREATE UNIQUE INDEX [UX_InventoryTransactionLines_Transaction_LineNumber] ON [dbo].[InventoryTransactionLines] ([CompanyId], [TransactionId], [LineNumber]);

CREATE INDEX [IX_InventoryTransactions_Company_Date_Type] ON [dbo].[InventoryTransactions] ([CompanyId], [TransactionDateUtc], [TransactionType]);

CREATE INDEX [IX_InventoryTransactions_Company_Status] ON [dbo].[InventoryTransactions] ([CompanyId], [Status]);

CREATE INDEX [IX_InventoryTransactions_CreatedByUserId] ON [dbo].[InventoryTransactions] ([CreatedByUserId]);

CREATE INDEX [IX_InventoryTransactions_PostedByUserId] ON [dbo].[InventoryTransactions] ([PostedByUserId]);

CREATE UNIQUE INDEX [UX_InventoryTransactions_CompanyId_TransactionNumber] ON [dbo].[InventoryTransactions] ([CompanyId], [TransactionNumber]);

CREATE UNIQUE INDEX [UX_InventoryTransactions_Reversal_Original] ON [dbo].[InventoryTransactions] ([ReversalOfCompanyId], [ReversalOfTransactionId]) WHERE [ReversalOfTransactionId] IS NOT NULL;

EXEC(N'CREATE TRIGGER dbo.TRG_InventoryTransactions_ImmutablePosted
ON dbo.InventoryTransactions
AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (SELECT 1 FROM deleted WHERE Status = 1)
    BEGIN
        RAISERROR(''Posted inventory transactions are immutable. Post a reversal instead.'', 16, 1);
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    END
END;');

EXEC(N'CREATE TRIGGER dbo.TRG_InventoryTransactionLines_ImmutablePosted
ON dbo.InventoryTransactionLines
AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM deleted d
        INNER JOIN dbo.InventoryTransactions t
            ON t.CompanyId = d.CompanyId AND t.Id = d.TransactionId
        WHERE t.Status = 1)
    BEGIN
        RAISERROR(''Posted inventory movement lines are immutable. Post a reversal instead.'', 16, 1);
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    END
END;');


-- Existing stock balances must be untouched by this schema-only migration.
IF (SELECT StockCount FROM #Phase7StockBaseline) <> (SELECT COUNT(*) FROM dbo.InventoryStocks)
    THROW 57006, 'Phase 7 did not preserve the existing inventory stock row count.', 1;

DROP TABLE #Phase7StockBaseline;


INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261215175442_Phase7InventoryLedger', N'10.0.10');

COMMIT;
GO

