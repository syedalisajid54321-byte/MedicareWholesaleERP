using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace MedicareWholesale.Wpf.Migrations
{
    /// <inheritdoc />
    public partial class Phase8SuppliersAndCustomers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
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
");

            migrationBuilder.CreateTable(
                name: "Customers",
                schema: "dbo",
                columns: table => new
                {
                    CustomerId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContactPerson = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    AlternativePhone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    OpeningBalance = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 0m),
                    TransactionBalance = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 0m),
                    CurrentBalance = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 0m),
                    CreditLimit = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 0m),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Customers", x => x.CustomerId);
                    table.CheckConstraint("CK_Customers_CreditLimit_NonNegative", "[CreditLimit] >= 0");
                    table.CheckConstraint("CK_Customers_CurrentBalance_Consistent", "[CurrentBalance] = [OpeningBalance] + [TransactionBalance]");
                    table.CheckConstraint("CK_Customers_Name_NotEmpty", "LEN(LTRIM(RTRIM([Name]))) > 0");
                    table.CheckConstraint("CK_Customers_OpeningBalance_NonNegative", "[OpeningBalance] >= 0");
                    table.CheckConstraint("CK_Customers_TransactionBalance_NonNegative", "[TransactionBalance] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "Suppliers",
                schema: "dbo",
                columns: table => new
                {
                    SupplierId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContactPerson = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    AlternativePhone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    OpeningBalance = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 0m),
                    TransactionBalance = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 0m),
                    CurrentBalance = table.Column<decimal>(type: "decimal(18,2)", nullable: false, defaultValue: 0m),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Suppliers", x => x.SupplierId);
                    table.UniqueConstraint("AK_Suppliers_CompanyId_SupplierId", x => new { x.CompanyId, x.SupplierId });
                    table.CheckConstraint("CK_Suppliers_CurrentBalance_Consistent", "[CurrentBalance] = [OpeningBalance] + [TransactionBalance]");
                    table.CheckConstraint("CK_Suppliers_Name_NotEmpty", "LEN(LTRIM(RTRIM([Name]))) > 0");
                    table.CheckConstraint("CK_Suppliers_OpeningBalance_NonNegative", "[OpeningBalance] >= 0");
                    table.CheckConstraint("CK_Suppliers_TransactionBalance_NonNegative", "[TransactionBalance] >= 0");
                    table.ForeignKey(
                        name: "FK_Suppliers_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerAuditLogs",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ChangedByUserId = table.Column<int>(type: "int", nullable: true),
                    ChangedByUsername = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerAuditLogs_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "dbo",
                        principalTable: "Customers",
                        principalColumn: "CustomerId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplierAuditLogs",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ChangedByUserId = table.Column<int>(type: "int", nullable: true),
                    ChangedByUsername = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierAuditLogs_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "dbo",
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Name" },
                values: new object[,]
                {
                    { 28, "suppliers.view", "View Suppliers", "View Suppliers" },
                    { 29, "suppliers.create", "Create Suppliers", "Create Suppliers" },
                    { 30, "suppliers.edit", "Edit Suppliers", "Edit Suppliers" },
                    { 31, "suppliers.deactivate", "Activate / Deactivate Suppliers", "Activate / Deactivate Suppliers" },
                    { 32, "customers.edit", "Edit Customers", "Edit Customers" },
                    { 33, "customers.deactivate", "Activate / Deactivate Customers", "Activate / Deactivate Customers" }
                });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 28, 2 },
                    { 29, 2 },
                    { 30, 2 },
                    { 31, 2 },
                    { 32, 2 },
                    { 33, 2 },
                    { 32, 3 },
                    { 28, 4 },
                    { 29, 4 },
                    { 30, 4 },
                    { 31, 4 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAuditLogs_CustomerId_OccurredAtUtc",
                schema: "dbo",
                table: "CustomerAuditLogs",
                columns: new[] { "CustomerId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_Name",
                schema: "dbo",
                table: "Customers",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "UX_Customers_NormalizedName",
                schema: "dbo",
                table: "Customers",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierAuditLogs_SupplierId_OccurredAtUtc",
                schema: "dbo",
                table: "SupplierAuditLogs",
                columns: new[] { "SupplierId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_CompanyId",
                schema: "dbo",
                table: "Suppliers",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_Name",
                schema: "dbo",
                table: "Suppliers",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "UX_Suppliers_CompanyId_NormalizedName",
                schema: "dbo",
                table: "Suppliers",
                columns: new[] { "CompanyId", "NormalizedName" },
                unique: true);

            migrationBuilder.Sql(@"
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
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
SET NOCOUNT ON;
SET XACT_ABORT ON;

-- Phase 8 rollback guard: destructive rollback is likewise rehearsal-only.
IF @@SERVERNAME <> N'DESKTOP-M57J4EO\SQLEXPRESS' OR DB_NAME() <> N'MedicareWholesaleDB_Phase3A_Rehearsal'
    THROW 58020, 'Phase 8 rollback may only target the authorized rehearsal database.', 1;
");

            migrationBuilder.DropTable(
                name: "CustomerAuditLogs",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "SupplierAuditLogs",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Customers",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Suppliers",
                schema: "dbo");

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 28, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 29, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 30, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 31, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 32, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 33, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 32, 3 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 28, 4 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 29, 4 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 30, 4 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 31, 4 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 28);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 29);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 30);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 31);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 32);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 33);
        }
    }
}
