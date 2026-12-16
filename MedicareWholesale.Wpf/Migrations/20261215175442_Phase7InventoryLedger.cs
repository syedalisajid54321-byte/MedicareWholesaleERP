using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace MedicareWholesale.Wpf.Migrations
{
    /// <inheritdoc />
    public partial class Phase7InventoryLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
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
");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Batches_CompanyId_MedicineId_Id",
                schema: "dbo",
                table: "Batches",
                columns: new[] { "CompanyId", "MedicineId", "Id" });

            migrationBuilder.CreateTable(
                name: "InventoryTransactionCounters",
                schema: "dbo",
                columns: table => new
                {
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    DateKey = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    NextValue = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryTransactionCounters", x => new { x.CompanyId, x.DateKey });
                    table.CheckConstraint("CK_InventoryTransactionCounters_DateKey_NotEmpty", "LEN(LTRIM(RTRIM([DateKey]))) > 0");
                    table.CheckConstraint("CK_InventoryTransactionCounters_NextValue_Positive", "[NextValue] > 0");
                    table.ForeignKey(
                        name: "FK_InventoryTransactionCounters_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryTransactions",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    TransactionNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    TransactionType = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TransactionDateUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    PostedByUserId = table.Column<int>(type: "int", nullable: true),
                    PostedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReversalOfCompanyId = table.Column<int>(type: "int", nullable: true),
                    ReversalOfTransactionId = table.Column<long>(type: "bigint", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryTransactions", x => x.Id);
                    table.UniqueConstraint("AK_InventoryTransactions_CompanyId_Id", x => new { x.CompanyId, x.Id });
                    table.CheckConstraint("CK_InventoryTransactions_Number_NotEmpty", "LEN(LTRIM(RTRIM([TransactionNumber]))) > 0");
                    table.CheckConstraint("CK_InventoryTransactions_PostedAudit", "[Status] <> 1 OR ([PostedByUserId] IS NOT NULL AND [PostedAtUtc] IS NOT NULL)");
                    table.CheckConstraint("CK_InventoryTransactions_Status_Range", "[Status] BETWEEN 0 AND 2");
                    table.CheckConstraint("CK_InventoryTransactions_Type_Range", "[TransactionType] BETWEEN 0 AND 5");
                    table.ForeignKey(
                        name: "FK_InventoryTransactions_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryTransactions_OriginalTransaction",
                        columns: x => new { x.ReversalOfCompanyId, x.ReversalOfTransactionId },
                        principalSchema: "dbo",
                        principalTable: "InventoryTransactions",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryTransactions_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryTransactions_Users_PostedByUserId",
                        column: x => x.PostedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryTransactionLines",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    TransactionId = table.Column<long>(type: "bigint", nullable: false),
                    LineNumber = table.Column<int>(type: "int", nullable: false),
                    WarehouseId = table.Column<int>(type: "int", nullable: false),
                    MedicineId = table.Column<int>(type: "int", nullable: false),
                    BatchId = table.Column<int>(type: "int", nullable: false),
                    Direction = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    QuantityBefore = table.Column<int>(type: "int", nullable: false),
                    QuantityAfter = table.Column<int>(type: "int", nullable: false),
                    ReservedQuantityBefore = table.Column<int>(type: "int", nullable: false),
                    ReservedQuantityAfter = table.Column<int>(type: "int", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryTransactionLines", x => x.Id);
                    table.CheckConstraint("CK_InventoryTransactionLines_After_NonNegative", "[QuantityAfter] >= 0 AND [ReservedQuantityAfter] >= 0");
                    table.CheckConstraint("CK_InventoryTransactionLines_After_ReservedValid", "[ReservedQuantityAfter] <= [QuantityAfter]");
                    table.CheckConstraint("CK_InventoryTransactionLines_Before_NonNegative", "[QuantityBefore] >= 0 AND [ReservedQuantityBefore] >= 0");
                    table.CheckConstraint("CK_InventoryTransactionLines_Direction_Range", "[Direction] BETWEEN 0 AND 1");
                    table.CheckConstraint("CK_InventoryTransactionLines_Quantity_Positive", "[Quantity] > 0");
                    table.CheckConstraint("CK_InventoryTransactionLines_UnitCost_NonNegative", "[UnitCost] >= 0");
                    table.ForeignKey(
                        name: "FK_InventoryTransactionLines_Batches_CompanyId_MedicineId_BatchId",
                        columns: x => new { x.CompanyId, x.MedicineId, x.BatchId },
                        principalSchema: "dbo",
                        principalTable: "Batches",
                        principalColumns: new[] { "CompanyId", "MedicineId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryTransactionLines_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryTransactionLines_Medicines_CompanyId_MedicineId",
                        columns: x => new { x.CompanyId, x.MedicineId },
                        principalSchema: "dbo",
                        principalTable: "Medicines",
                        principalColumns: new[] { "CompanyId", "MedicineId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryTransactionLines_Transactions_CompanyId_TransactionId",
                        columns: x => new { x.CompanyId, x.TransactionId },
                        principalSchema: "dbo",
                        principalTable: "InventoryTransactions",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryTransactionLines_Warehouses_CompanyId_WarehouseId",
                        columns: x => new { x.CompanyId, x.WarehouseId },
                        principalSchema: "dbo",
                        principalTable: "Warehouses",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Name" },
                values: new object[,]
                {
                    { 23, "inventory.transactions.view", "View Inventory Transactions", "View Inventory Transactions" },
                    { 24, "inventory.transactions.post", "Post Inventory Transactions", "Post Inventory Transactions" },
                    { 25, "inventory.transactions.adjust", "Adjust Inventory Stock", "Adjust Inventory Stock" },
                    { 26, "inventory.transactions.reverse", "Reverse Inventory Transactions", "Reverse Inventory Transactions" },
                    { 27, "inventory.reports.view", "View Inventory Reports", "View Inventory Reports" }
                });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 23, 2 },
                    { 24, 2 },
                    { 25, 2 },
                    { 26, 2 },
                    { 27, 2 },
                    { 23, 3 },
                    { 23, 4 },
                    { 24, 4 },
                    { 27, 4 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransactionLines_Company_Medicine_Batch",
                schema: "dbo",
                table: "InventoryTransactionLines",
                columns: new[] { "CompanyId", "MedicineId", "BatchId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransactionLines_Company_Warehouse_Batch",
                schema: "dbo",
                table: "InventoryTransactionLines",
                columns: new[] { "CompanyId", "WarehouseId", "BatchId" });

            migrationBuilder.CreateIndex(
                name: "UX_InventoryTransactionLines_Transaction_LineNumber",
                schema: "dbo",
                table: "InventoryTransactionLines",
                columns: new[] { "CompanyId", "TransactionId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransactions_Company_Date_Type",
                schema: "dbo",
                table: "InventoryTransactions",
                columns: new[] { "CompanyId", "TransactionDateUtc", "TransactionType" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransactions_Company_Status",
                schema: "dbo",
                table: "InventoryTransactions",
                columns: new[] { "CompanyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransactions_CreatedByUserId",
                schema: "dbo",
                table: "InventoryTransactions",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransactions_PostedByUserId",
                schema: "dbo",
                table: "InventoryTransactions",
                column: "PostedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_InventoryTransactions_CompanyId_TransactionNumber",
                schema: "dbo",
                table: "InventoryTransactions",
                columns: new[] { "CompanyId", "TransactionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_InventoryTransactions_Reversal_Original",
                schema: "dbo",
                table: "InventoryTransactions",
                columns: new[] { "ReversalOfCompanyId", "ReversalOfTransactionId" },
                unique: true,
                filter: "[ReversalOfTransactionId] IS NOT NULL");

            // Dynamic SQL keeps CREATE TRIGGER valid inside a single EF migration batch
            // without relying on SSMS-only GO separators.
            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER dbo.TRG_InventoryTransactions_ImmutablePosted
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
END;');");

            migrationBuilder.Sql(@"EXEC(N'CREATE TRIGGER dbo.TRG_InventoryTransactionLines_ImmutablePosted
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
END;');");

            migrationBuilder.Sql(@"
-- Existing stock balances must be untouched by this schema-only migration.
IF (SELECT StockCount FROM #Phase7StockBaseline) <> (SELECT COUNT(*) FROM dbo.InventoryStocks)
    THROW 57006, 'Phase 7 did not preserve the existing inventory stock row count.', 1;

DROP TABLE #Phase7StockBaseline;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS dbo.TRG_InventoryTransactionLines_ImmutablePosted;
DROP TRIGGER IF EXISTS dbo.TRG_InventoryTransactions_ImmutablePosted;
");

            migrationBuilder.DropTable(
                name: "InventoryTransactionCounters",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "InventoryTransactionLines",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "InventoryTransactions",
                schema: "dbo");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Batches_CompanyId_MedicineId_Id",
                schema: "dbo",
                table: "Batches");

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 23, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 24, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 25, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 26, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 27, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 23, 3 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 23, 4 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 24, 4 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 27, 4 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 23);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 24);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 25);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 26);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 27);
        }
    }
}
