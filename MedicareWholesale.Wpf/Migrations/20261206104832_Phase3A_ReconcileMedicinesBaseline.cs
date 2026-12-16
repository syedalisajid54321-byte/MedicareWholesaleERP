using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MedicareWholesale.Wpf.Migrations
{
    /// <inheritdoc />
    public partial class Phase3A_ReconcileMedicinesBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // PHASE 3A RECONCILIATION (INTENTIONAL, REVIEWED)
            // -------------------------------------------------
            // Context:
            // - InitialCreate created dbo.Companies and is already applied in existing installations.
            // - dbo.Medicines already exists in the current database (verified), but was missing from
            //   the EF model snapshot/migrations. A normal scaffold would emit CreateTable("Medicines"),
            //   which is unsafe for existing installations.
            //
            // Behavior:
            // - Fresh database: creates dbo.Medicines with the exact schema mapped by MedicineConfiguration.
            // - Existing database: validates the existing dbo.Medicines schema is compatible; does nothing
            //   if compatible, or throws a clear error if incompatible. No data is modified.
            //
            // Safety:
            // - No changes to dbo.Companies.
            // - No DROP/ALTER of existing dbo.Medicines data.
            // - Guarded/idempotent SQL.
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[Medicines]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Medicines]
    (
        [MedicineId]    int             NOT NULL IDENTITY(1,1),
        [MedicineName]  nvarchar(200)   NOT NULL,
        [BrandName]     nvarchar(200)   NULL,
        [GenericName]   nvarchar(200)   NULL,
        [Category]      nvarchar(100)   NULL,
        [Strength]      nvarchar(100)   NULL,
        [DosageForm]    nvarchar(100)   NULL,
        [Barcode]       nvarchar(100)   NULL,
        [PurchasePrice] decimal(18,2)   NOT NULL CONSTRAINT [DF_Medicines_PurchasePrice] DEFAULT ((0)),
        [SellingPrice]  decimal(18,2)   NOT NULL CONSTRAINT [DF_Medicines_SellingPrice]  DEFAULT ((0)),
        [IsActive]      bit             NOT NULL CONSTRAINT [DF_Medicines_IsActive]      DEFAULT ((1)),
        [CreatedAt]     datetime2       NOT NULL CONSTRAINT [DF_Medicines_CreatedAt]     DEFAULT (sysdatetime()),
        CONSTRAINT [PK_Medicines] PRIMARY KEY ([MedicineId])
    );
END
ELSE
BEGIN
    DECLARE @errors nvarchar(max) = N'';

    -- Required columns existence + type/nullability/length/precision/scale checks
    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Medicines]') AND name = N'MedicineId')
        SET @errors += N' Missing column MedicineId;';
    ELSE IF EXISTS (
        SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'MedicineId'
          AND NOT (t.name = N'int' AND c.is_nullable = 0 AND c.is_identity = 1))
        SET @errors += N' MedicineId must be int NOT NULL IDENTITY;';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Medicines]') AND name = N'MedicineName')
        SET @errors += N' Missing column MedicineName;';
    ELSE IF EXISTS (
        SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'MedicineName'
          AND NOT (t.name = N'nvarchar' AND c.max_length = 400 AND c.is_nullable = 0))
        SET @errors += N' MedicineName must be nvarchar(200) NOT NULL;';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Medicines]') AND name = N'BrandName')
        SET @errors += N' Missing column BrandName;';
    ELSE IF EXISTS (
        SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'BrandName'
          AND NOT (t.name = N'nvarchar' AND c.max_length = 400 AND c.is_nullable = 1))
        SET @errors += N' BrandName must be nvarchar(200) NULL;';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Medicines]') AND name = N'GenericName')
        SET @errors += N' Missing column GenericName;';
    ELSE IF EXISTS (
        SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'GenericName'
          AND NOT (t.name = N'nvarchar' AND c.max_length = 400 AND c.is_nullable = 1))
        SET @errors += N' GenericName must be nvarchar(200) NULL;';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Medicines]') AND name = N'Category')
        SET @errors += N' Missing column Category;';
    ELSE IF EXISTS (
        SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'Category'
          AND NOT (t.name = N'nvarchar' AND c.max_length = 200 AND c.is_nullable = 1))
        SET @errors += N' Category must be nvarchar(100) NULL;';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Medicines]') AND name = N'Strength')
        SET @errors += N' Missing column Strength;';
    ELSE IF EXISTS (
        SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'Strength'
          AND NOT (t.name = N'nvarchar' AND c.max_length = 200 AND c.is_nullable = 1))
        SET @errors += N' Strength must be nvarchar(100) NULL;';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Medicines]') AND name = N'DosageForm')
        SET @errors += N' Missing column DosageForm;';
    ELSE IF EXISTS (
        SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'DosageForm'
          AND NOT (t.name = N'nvarchar' AND c.max_length = 200 AND c.is_nullable = 1))
        SET @errors += N' DosageForm must be nvarchar(100) NULL;';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Medicines]') AND name = N'Barcode')
        SET @errors += N' Missing column Barcode;';
    ELSE IF EXISTS (
        SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'Barcode'
          AND NOT (t.name = N'nvarchar' AND c.max_length = 200 AND c.is_nullable = 1))
        SET @errors += N' Barcode must be nvarchar(100) NULL;';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Medicines]') AND name = N'PurchasePrice')
        SET @errors += N' Missing column PurchasePrice;';
    ELSE IF EXISTS (
        SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'PurchasePrice'
          AND NOT (t.name = N'decimal' AND c.precision = 18 AND c.scale = 2 AND c.is_nullable = 0))
        SET @errors += N' PurchasePrice must be decimal(18,2) NOT NULL;';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Medicines]') AND name = N'SellingPrice')
        SET @errors += N' Missing column SellingPrice;';
    ELSE IF EXISTS (
        SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'SellingPrice'
          AND NOT (t.name = N'decimal' AND c.precision = 18 AND c.scale = 2 AND c.is_nullable = 0))
        SET @errors += N' SellingPrice must be decimal(18,2) NOT NULL;';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Medicines]') AND name = N'IsActive')
        SET @errors += N' Missing column IsActive;';
    ELSE IF EXISTS (
        SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'IsActive'
          AND NOT (t.name = N'bit' AND c.is_nullable = 0))
        SET @errors += N' IsActive must be bit NOT NULL;';

    IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Medicines]') AND name = N'CreatedAt')
        SET @errors += N' Missing column CreatedAt;';
    ELSE IF EXISTS (
        SELECT 1 FROM sys.columns c JOIN sys.types t ON c.user_type_id = t.user_type_id
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'CreatedAt'
          AND NOT (t.name = N'datetime2' AND c.is_nullable = 0))
        SET @errors += N' CreatedAt must be datetime2 NOT NULL;';

    -- Primary key check (must exist on MedicineId)
    IF NOT EXISTS (
        SELECT 1
        FROM sys.key_constraints kc
        JOIN sys.index_columns ic ON kc.parent_object_id = ic.object_id AND kc.unique_index_id = ic.index_id
        JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
        WHERE kc.parent_object_id = OBJECT_ID(N'[dbo].[Medicines]')
          AND kc.type = 'PK'
          AND c.name = N'MedicineId')
        SET @errors += N' Primary key on MedicineId is missing or incompatible;';

    -- Identity check (defensive)
    IF NOT EXISTS (
        SELECT 1 FROM sys.columns c
        WHERE c.object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'MedicineId' AND c.is_identity = 1)
        SET @errors += N' MedicineId identity flag is missing;';

    -- Default constraint checks (name-agnostic; validate definition presence)
    IF NOT EXISTS (
        SELECT 1 FROM sys.default_constraints dc
        JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
        WHERE dc.parent_object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'PurchasePrice'
          AND REPLACE(REPLACE(REPLACE(dc.definition, '(', ''), ')', ''), ' ', '') IN ('0', '0.0', '0.00'))
        SET @errors += N' Default for PurchasePrice(0) is missing or incompatible;';

    IF NOT EXISTS (
        SELECT 1 FROM sys.default_constraints dc
        JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
        WHERE dc.parent_object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'SellingPrice'
          AND REPLACE(REPLACE(REPLACE(dc.definition, '(', ''), ')', ''), ' ', '') IN ('0', '0.0', '0.00'))
        SET @errors += N' Default for SellingPrice(0) is missing or incompatible;';

    IF NOT EXISTS (
        SELECT 1 FROM sys.default_constraints dc
        JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
        WHERE dc.parent_object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'IsActive'
          AND REPLACE(REPLACE(REPLACE(LOWER(dc.definition), '(', ''), ')', ''), ' ', '') IN ('1', 'CONVERTbit1'))
        SET @errors += N' Default for IsActive(1) is missing or incompatible;';

    IF NOT EXISTS (
        SELECT 1 FROM sys.default_constraints dc
        JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
        WHERE dc.parent_object_id = OBJECT_ID(N'[dbo].[Medicines]') AND c.name = N'CreatedAt'
          AND LOWER(dc.definition) LIKE '%sysdatetime%')
        SET @errors += N' Default for CreatedAt(sysdatetime()) is missing or incompatible;';

    IF (@errors <> N'')
    BEGIN
        DECLARE @msg nvarchar(2048) = N'Phase3A_ReconcileMedicinesBaseline: existing dbo.Medicines schema is incompatible with EF model.' + @errors;
        THROW 50001, @msg, 1;
    END
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // INTENTIONALLY NON-DESTRUCTIVE.
            // This reconciliation migration must never drop dbo.Medicines or delete its data.
            // - Existing installations: dbo.Medicines predates this migration and contains business data.
            // - Fresh installations: dropping would cause data loss and is not a safe rollback for a baseline reconciliation.
            // Rollback strategy for schema reconciliation is to restore the verified database backup (see Phase 2/backup procedure).
            migrationBuilder.Sql(@"
-- Phase3A_ReconcileMedicinesBaseline Down: intentionally no-op.
-- dbo.Medicines is not dropped to protect existing data.
");
        }
    }
}
