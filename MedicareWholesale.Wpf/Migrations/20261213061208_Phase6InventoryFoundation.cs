using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace MedicareWholesale.Wpf.Migrations
{
    /// <inheritdoc />
    public partial class Phase6InventoryFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CategoryId",
                schema: "dbo",
                table: "Medicines",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CompanyId",
                schema: "dbo",
                table: "Medicines",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedMedicineName",
                schema: "dbo",
                table: "Medicines",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReorderLevel",
                schema: "dbo",
                table: "Medicines",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "dbo",
                table: "Medicines",
                type: "rowversion",
                rowVersion: true,
                nullable: false);

            migrationBuilder.AddColumn<string>(
                name: "Unit",
                schema: "dbo",
                table: "Medicines",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                schema: "dbo",
                table: "Medicines",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.Sql(@"
-- ---------------------------------------------------------------------------
-- Phase 6 preflight and legacy backfill.
-- All statements run inside the migration transaction. Any THROW aborts the
-- migration before the new schema is committed, so a failed run never leaves
-- a partially applied Phase 6 state behind.
-- ---------------------------------------------------------------------------

IF EXISTS (SELECT 1 FROM dbo.Medicines WHERE LEN(LTRIM(RTRIM(ISNULL([MedicineName], N'')))) = 0)
BEGIN
    ;THROW 51020, 'Cannot add the medicine ownership columns: at least one medicine has a blank name.', 1;
END;

IF EXISTS (SELECT 1 FROM dbo.Medicines WHERE [PurchasePrice] < 0 OR [SellingPrice] < 0)
BEGIN
    ;THROW 51021, 'Cannot add the medicine price constraints: at least one medicine has a negative price.', 1;
END;

DECLARE @legacyCompanyId int =
    (SELECT TOP (1) [Id] FROM dbo.Companies WHERE [IsActive] = 1 ORDER BY [Id]);

IF @legacyCompanyId IS NULL
BEGIN
    ;THROW 51022, 'Cannot add medicine ownership: no active company exists to receive legacy medicines.', 1;
END;

IF EXISTS (
    SELECT 1
    FROM dbo.Medicines
    WHERE LEN(UPPER(LTRIM(RTRIM(ISNULL([MedicineName], N''))))) > 200)
BEGIN
    ;THROW 51024, 'Cannot normalize medicine names: at least one trimmed medicine name exceeds the 200-character normalized column limit.', 1;
END;

UPDATE dbo.Medicines
SET [CompanyId] = @legacyCompanyId,
    [NormalizedMedicineName] = UPPER(LTRIM(RTRIM([MedicineName])))
WHERE [CompanyId] IS NULL OR [NormalizedMedicineName] IS NULL;

IF EXISTS (
    SELECT 1
    FROM dbo.Medicines
    GROUP BY [CompanyId], [NormalizedMedicineName]
    HAVING COUNT(*) > 1)
BEGIN
    ;THROW 51023, 'Cannot add the unique medicine-name index: duplicate normalized medicine names exist for the same company.', 1;
END;
");

            migrationBuilder.AlterColumn<int>(
                name: "CompanyId",
                schema: "dbo",
                table: "Medicines",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NormalizedMedicineName",
                schema: "dbo",
                table: "Medicines",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Medicines_CompanyId_MedicineId",
                schema: "dbo",
                table: "Medicines",
                columns: new[] { "CompanyId", "MedicineId" });

            migrationBuilder.CreateTable(
                name: "Batches",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    MedicineId = table.Column<int>(type: "int", nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    NormalizedBatchNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ManufacturingDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PurchasePrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Batches", x => x.Id);
                    table.UniqueConstraint("AK_Batches_CompanyId_Id", x => new { x.CompanyId, x.Id });
                    table.CheckConstraint("CK_Batches_ExpiryDate_NotBeforeManufacturing", "[ManufacturingDate] IS NULL OR [ExpiryDate] >= [ManufacturingDate]");
                    table.CheckConstraint("CK_Batches_PurchasePrice_NonNegative", "[PurchasePrice] >= 0");
                    table.ForeignKey(
                        name: "FK_Batches_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Batches_Medicines_CompanyId_MedicineId",
                        columns: x => new { x.CompanyId, x.MedicineId },
                        principalSchema: "dbo",
                        principalTable: "Medicines",
                        principalColumns: new[] { "CompanyId", "MedicineId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Categories",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                    table.UniqueConstraint("AK_Categories_CompanyId_Id", x => new { x.CompanyId, x.Id });
                    table.CheckConstraint("CK_Categories_Name_NotEmpty", "LEN(LTRIM(RTRIM([Name]))) > 0");
                    table.ForeignKey(
                        name: "FK_Categories_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Warehouses",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Warehouses", x => x.Id);
                    table.UniqueConstraint("AK_Warehouses_CompanyId_Id", x => new { x.CompanyId, x.Id });
                    table.CheckConstraint("CK_Warehouses_Name_NotEmpty", "LEN(LTRIM(RTRIM([Name]))) > 0");
                    table.ForeignKey(
                        name: "FK_Warehouses_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryStocks",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    WarehouseId = table.Column<int>(type: "int", nullable: false),
                    BatchId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    ReservedQuantity = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryStocks", x => x.Id);
                    table.CheckConstraint("CK_InventoryStocks_Quantity_NonNegative", "[Quantity] >= 0");
                    table.CheckConstraint("CK_InventoryStocks_Reserved_NonNegative", "[ReservedQuantity] >= 0");
                    table.CheckConstraint("CK_InventoryStocks_Reserved_NotAboveQuantity", "[ReservedQuantity] <= [Quantity]");
                    table.ForeignKey(
                        name: "FK_InventoryStocks_Batches_CompanyId_BatchId",
                        columns: x => new { x.CompanyId, x.BatchId },
                        principalSchema: "dbo",
                        principalTable: "Batches",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryStocks_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryStocks_Warehouses_CompanyId_WarehouseId",
                        columns: x => new { x.CompanyId, x.WarehouseId },
                        principalSchema: "dbo",
                        principalTable: "Warehouses",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql(@"
-- ---------------------------------------------------------------------------
-- Phase 6 permission preflight. Seeding is collected in Phase 6 only.
-- ---------------------------------------------------------------------------

IF EXISTS (
    SELECT 1
    FROM dbo.Permissions
    WHERE [Id] IN (21, 22)
       OR [Code] IN (N'inventory.manage', N'categories.manage'))
BEGIN
    ;THROW 51025, 'Cannot seed Phase 6 permissions: permission id 21/22 or its code already exists.', 1;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE [Id] = 2 AND [Name] = N'Manager')
BEGIN
    ;THROW 51026, 'Cannot grant Phase 6 permissions: Manager role Id 2 was not found.', 1;
END;

IF EXISTS (SELECT 1 FROM dbo.RolePermissions WHERE [RoleId] = 2 AND [PermissionId] IN (21, 22))
BEGIN
    ;THROW 51027, 'Cannot grant Phase 6 permissions to Manager: a grant for permission 21 or 22 already exists.', 1;
END;
");

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Name" },
                values: new object[,]
                {
                    { 21, "inventory.manage", "Manage Warehouses, Batches, and Stock", "Manage Warehouses, Batches, and Stock" },
                    { 22, "categories.manage", "Manage Medicine Categories", "Manage Medicine Categories" }
                });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 21, 2 },
                    { 22, 2 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Medicines_CompanyId_CategoryId",
                schema: "dbo",
                table: "Medicines",
                columns: new[] { "CompanyId", "CategoryId" });

            migrationBuilder.CreateIndex(
                name: "UX_Medicines_CompanyId_NormalizedMedicineName",
                schema: "dbo",
                table: "Medicines",
                columns: new[] { "CompanyId", "NormalizedMedicineName" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Medicines_Name_NotEmpty",
                schema: "dbo",
                table: "Medicines",
                sql: "LEN(LTRIM(RTRIM([MedicineName]))) > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Medicines_PurchasePrice_NonNegative",
                schema: "dbo",
                table: "Medicines",
                sql: "[PurchasePrice] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Medicines_ReorderLevel_NonNegative",
                schema: "dbo",
                table: "Medicines",
                sql: "[ReorderLevel] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Medicines_SellingPrice_NonNegative",
                schema: "dbo",
                table: "Medicines",
                sql: "[SellingPrice] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_Batches_CompanyId_ExpiryDate",
                schema: "dbo",
                table: "Batches",
                columns: new[] { "CompanyId", "ExpiryDate" });

            migrationBuilder.CreateIndex(
                name: "UX_Batches_CompanyId_MedicineId_NormalizedBatchNumber",
                schema: "dbo",
                table: "Batches",
                columns: new[] { "CompanyId", "MedicineId", "NormalizedBatchNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Categories_CompanyId_NormalizedName",
                schema: "dbo",
                table: "Categories",
                columns: new[] { "CompanyId", "NormalizedName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStocks_BatchId",
                schema: "dbo",
                table: "InventoryStocks",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStocks_CompanyId_BatchId",
                schema: "dbo",
                table: "InventoryStocks",
                columns: new[] { "CompanyId", "BatchId" });

            migrationBuilder.CreateIndex(
                name: "UX_InventoryStocks_CompanyId_WarehouseId_BatchId",
                schema: "dbo",
                table: "InventoryStocks",
                columns: new[] { "CompanyId", "WarehouseId", "BatchId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Warehouses_CompanyId_NormalizedName",
                schema: "dbo",
                table: "Warehouses",
                columns: new[] { "CompanyId", "NormalizedName" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Medicines_Categories_CompanyId_CategoryId",
                schema: "dbo",
                table: "Medicines",
                columns: new[] { "CompanyId", "CategoryId" },
                principalSchema: "dbo",
                principalTable: "Categories",
                principalColumns: new[] { "CompanyId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Medicines_Companies_CompanyId",
                schema: "dbo",
                table: "Medicines",
                column: "CompanyId",
                principalSchema: "dbo",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Medicines_Categories_CompanyId_CategoryId",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropForeignKey(
                name: "FK_Medicines_Companies_CompanyId",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropTable(
                name: "Categories",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "InventoryStocks",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Batches",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Warehouses",
                schema: "dbo");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Medicines_CompanyId_MedicineId",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropIndex(
                name: "IX_Medicines_CompanyId_CategoryId",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropIndex(
                name: "UX_Medicines_CompanyId_NormalizedMedicineName",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Medicines_Name_NotEmpty",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Medicines_PurchasePrice_NonNegative",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Medicines_ReorderLevel_NonNegative",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Medicines_SellingPrice_NonNegative",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 21, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 22, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 21);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 22);

            migrationBuilder.DropColumn(
                name: "CategoryId",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "CompanyId",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "NormalizedMedicineName",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "ReorderLevel",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "Unit",
                schema: "dbo",
                table: "Medicines");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                schema: "dbo",
                table: "Medicines");
        }
    }
}
