using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace MedicareWholesale.Wpf.Migrations
{
    /// <inheritdoc />
    public partial class Phase9PurchasingAndGoodsReceiving : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PurchaseDocumentCounters",
                schema: "dbo",
                columns: table => new
                {
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    DocumentType = table.Column<int>(type: "int", nullable: false),
                    DateKey = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    NextValue = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseDocumentCounters", x => new { x.CompanyId, x.DocumentType, x.DateKey });
                    table.CheckConstraint("CK_PurchaseDocumentCounters_DateKey_NotEmpty", "LEN(LTRIM(RTRIM([DateKey]))) = 8");
                    table.CheckConstraint("CK_PurchaseDocumentCounters_NextValue_Positive", "[NextValue] > 0");
                    table.CheckConstraint("CK_PurchaseDocumentCounters_Type_Range", "[DocumentType] BETWEEN 0 AND 1");
                    table.ForeignKey(
                        name: "FK_PurchaseDocumentCounters_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseOrders",
                schema: "dbo",
                columns: table => new
                {
                    PurchaseOrderId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    OrderNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    OrderDateUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RequiredDateUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Reference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ReceivedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ApprovedByUserId = table.Column<int>(type: "int", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CancelledByUserId = table.Column<int>(type: "int", nullable: true),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseOrders", x => x.PurchaseOrderId);
                    table.UniqueConstraint("AK_PurchaseOrders_CompanyId_PurchaseOrderId", x => new { x.CompanyId, x.PurchaseOrderId });
                    table.CheckConstraint("CK_PurchaseOrders_Approval_Audit", "[Status] IN (0, 4) OR ([ApprovedByUserId] IS NOT NULL AND [ApprovedAtUtc] IS NOT NULL)");
                    table.CheckConstraint("CK_PurchaseOrders_Cancel_Audit", "[Status] <> 4 OR ([CancelledByUserId] IS NOT NULL AND [CancelledAtUtc] IS NOT NULL AND LEN(LTRIM(RTRIM([CancellationReason]))) > 0)");
                    table.CheckConstraint("CK_PurchaseOrders_Number_NotEmpty", "LEN(LTRIM(RTRIM([OrderNumber]))) > 0");
                    table.CheckConstraint("CK_PurchaseOrders_Received_NonNegative", "[ReceivedAmount] >= 0");
                    table.CheckConstraint("CK_PurchaseOrders_Received_NotAboveTotal", "[ReceivedAmount] <= [TotalAmount]");
                    table.CheckConstraint("CK_PurchaseOrders_Status_Range", "[Status] BETWEEN 0 AND 4");
                    table.CheckConstraint("CK_PurchaseOrders_Total_NonNegative", "[TotalAmount] >= 0");
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_Suppliers_CompanyId_SupplierId",
                        columns: x => new { x.CompanyId, x.SupplierId },
                        principalSchema: "dbo",
                        principalTable: "Suppliers",
                        principalColumns: new[] { "CompanyId", "SupplierId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_Users_ApprovedByUserId",
                        column: x => x.ApprovedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_Users_CancelledByUserId",
                        column: x => x.CancelledByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GoodsReceipts",
                schema: "dbo",
                columns: table => new
                {
                    GoodsReceiptId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    PurchaseOrderId = table.Column<long>(type: "bigint", nullable: false),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    WarehouseId = table.Column<int>(type: "int", nullable: false),
                    ReceiptNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ReceivedDateUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    InventoryTransactionId = table.Column<long>(type: "bigint", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsReceipts", x => x.GoodsReceiptId);
                    table.UniqueConstraint("AK_GoodsReceipts_CompanyId_GoodsReceiptId", x => new { x.CompanyId, x.GoodsReceiptId });
                    table.CheckConstraint("CK_GoodsReceipts_IdempotencyKey_NotEmpty", "LEN(LTRIM(RTRIM([IdempotencyKey]))) > 0");
                    table.CheckConstraint("CK_GoodsReceipts_Number_NotEmpty", "LEN(LTRIM(RTRIM([ReceiptNumber]))) > 0");
                    table.CheckConstraint("CK_GoodsReceipts_RequestHash_NotEmpty", "LEN(LTRIM(RTRIM([RequestHash]))) > 0");
                    table.CheckConstraint("CK_GoodsReceipts_Total_NonNegative", "[TotalAmount] >= 0");
                    table.ForeignKey(
                        name: "FK_GoodsReceipts_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceipts_InventoryTransactions_CompanyId_TransactionId",
                        columns: x => new { x.CompanyId, x.InventoryTransactionId },
                        principalSchema: "dbo",
                        principalTable: "InventoryTransactions",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceipts_Orders_CompanyId_PurchaseOrderId",
                        columns: x => new { x.CompanyId, x.PurchaseOrderId },
                        principalSchema: "dbo",
                        principalTable: "PurchaseOrders",
                        principalColumns: new[] { "CompanyId", "PurchaseOrderId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceipts_Suppliers_CompanyId_SupplierId",
                        columns: x => new { x.CompanyId, x.SupplierId },
                        principalSchema: "dbo",
                        principalTable: "Suppliers",
                        principalColumns: new[] { "CompanyId", "SupplierId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceipts_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceipts_Warehouses_CompanyId_WarehouseId",
                        columns: x => new { x.CompanyId, x.WarehouseId },
                        principalSchema: "dbo",
                        principalTable: "Warehouses",
                        principalColumns: new[] { "CompanyId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseOrderLines",
                schema: "dbo",
                columns: table => new
                {
                    PurchaseOrderLineId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    PurchaseOrderId = table.Column<long>(type: "bigint", nullable: false),
                    LineNumber = table.Column<int>(type: "int", nullable: false),
                    MedicineId = table.Column<int>(type: "int", nullable: false),
                    QuantityOrdered = table.Column<int>(type: "int", nullable: false),
                    QuantityReceived = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    UnitCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseOrderLines", x => x.PurchaseOrderLineId);
                    table.UniqueConstraint("AK_PurchaseOrderLines_CompanyId_PurchaseOrderLineId", x => new { x.CompanyId, x.PurchaseOrderLineId });
                    table.CheckConstraint("CK_PurchaseOrderLines_LineTotal_Consistent", "[LineTotal] = [QuantityOrdered] * [UnitCost]");
                    table.CheckConstraint("CK_PurchaseOrderLines_QuantityOrdered_Positive", "[QuantityOrdered] > 0");
                    table.CheckConstraint("CK_PurchaseOrderLines_QuantityReceived_NonNegative", "[QuantityReceived] >= 0");
                    table.CheckConstraint("CK_PurchaseOrderLines_Received_NotAboveOrdered", "[QuantityReceived] <= [QuantityOrdered]");
                    table.CheckConstraint("CK_PurchaseOrderLines_UnitCost_NonNegative", "[UnitCost] >= 0");
                    table.ForeignKey(
                        name: "FK_PurchaseOrderLines_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderLines_Medicines_CompanyId_MedicineId",
                        columns: x => new { x.CompanyId, x.MedicineId },
                        principalSchema: "dbo",
                        principalTable: "Medicines",
                        principalColumns: new[] { "CompanyId", "MedicineId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderLines_Orders_CompanyId_PurchaseOrderId",
                        columns: x => new { x.CompanyId, x.PurchaseOrderId },
                        principalSchema: "dbo",
                        principalTable: "PurchaseOrders",
                        principalColumns: new[] { "CompanyId", "PurchaseOrderId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseAuditLogs",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    PurchaseOrderId = table.Column<long>(type: "bigint", nullable: true),
                    GoodsReceiptId = table.Column<long>(type: "bigint", nullable: true),
                    Action = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ChangedByUserId = table.Column<int>(type: "int", nullable: true),
                    ChangedByUsername = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseAuditLogs", x => x.Id);
                    table.CheckConstraint("CK_PurchaseAuditLogs_Action_NotEmpty", "LEN(LTRIM(RTRIM([Action]))) > 0");
                    table.CheckConstraint("CK_PurchaseAuditLogs_Details_NotEmpty", "LEN(LTRIM(RTRIM([Details]))) > 0");
                    table.CheckConstraint("CK_PurchaseAuditLogs_Document_Required", "[PurchaseOrderId] IS NOT NULL OR [GoodsReceiptId] IS NOT NULL");
                    table.CheckConstraint("CK_PurchaseAuditLogs_User_NotEmpty", "LEN(LTRIM(RTRIM([ChangedByUsername]))) > 0");
                    table.ForeignKey(
                        name: "FK_PurchaseAuditLogs_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseAuditLogs_Orders_CompanyId_PurchaseOrderId",
                        columns: x => new { x.CompanyId, x.PurchaseOrderId },
                        principalSchema: "dbo",
                        principalTable: "PurchaseOrders",
                        principalColumns: new[] { "CompanyId", "PurchaseOrderId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseAuditLogs_Receipts_CompanyId_GoodsReceiptId",
                        columns: x => new { x.CompanyId, x.GoodsReceiptId },
                        principalSchema: "dbo",
                        principalTable: "GoodsReceipts",
                        principalColumns: new[] { "CompanyId", "GoodsReceiptId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseAuditLogs_Users_ChangedByUserId",
                        column: x => x.ChangedByUserId,
                        principalSchema: "dbo",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GoodsReceiptLines",
                schema: "dbo",
                columns: table => new
                {
                    GoodsReceiptLineId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    GoodsReceiptId = table.Column<long>(type: "bigint", nullable: false),
                    PurchaseOrderLineId = table.Column<long>(type: "bigint", nullable: false),
                    MedicineId = table.Column<int>(type: "int", nullable: false),
                    BatchId = table.Column<int>(type: "int", nullable: false),
                    InventoryTransactionId = table.Column<long>(type: "bigint", nullable: false),
                    InventoryTransactionLineId = table.Column<long>(type: "bigint", nullable: false),
                    QuantityReceived = table.Column<int>(type: "int", nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ExtendedCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsReceiptLines", x => x.GoodsReceiptLineId);
                    table.CheckConstraint("CK_GoodsReceiptLines_ExtendedCost_Consistent", "[ExtendedCost] = [QuantityReceived] * [UnitCost]");
                    table.CheckConstraint("CK_GoodsReceiptLines_ExtendedCost_NonNegative", "[ExtendedCost] >= 0");
                    table.CheckConstraint("CK_GoodsReceiptLines_Quantity_Positive", "[QuantityReceived] > 0");
                    table.CheckConstraint("CK_GoodsReceiptLines_UnitCost_NonNegative", "[UnitCost] >= 0");
                    table.ForeignKey(
                        name: "FK_GoodsReceiptLines_Batches_CompanyId_MedicineId_BatchId",
                        columns: x => new { x.CompanyId, x.MedicineId, x.BatchId },
                        principalSchema: "dbo",
                        principalTable: "Batches",
                        principalColumns: new[] { "CompanyId", "MedicineId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceiptLines_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceiptLines_OrderLines_CompanyId_PurchaseOrderLineId",
                        columns: x => new { x.CompanyId, x.PurchaseOrderLineId },
                        principalSchema: "dbo",
                        principalTable: "PurchaseOrderLines",
                        principalColumns: new[] { "CompanyId", "PurchaseOrderLineId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceiptLines_Receipts_CompanyId_GoodsReceiptId",
                        columns: x => new { x.CompanyId, x.GoodsReceiptId },
                        principalSchema: "dbo",
                        principalTable: "GoodsReceipts",
                        principalColumns: new[] { "CompanyId", "GoodsReceiptId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Name" },
                values: new object[,]
                {
                    { 34, "purchases.edit", "Edit Purchase Orders", "Edit Purchase Orders" },
                    { 35, "purchases.approve", "Approve Purchase Orders", "Approve Purchase Orders" },
                    { 36, "purchases.cancel", "Cancel Purchase Orders", "Cancel Purchase Orders" },
                    { 37, "purchases.receive", "Receive Goods", "Receive Goods" }
                });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 34, 2 },
                    { 35, 2 },
                    { 36, 2 },
                    { 37, 2 },
                    { 37, 4 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLines_Company_Medicine_Batch",
                schema: "dbo",
                table: "GoodsReceiptLines",
                columns: new[] { "CompanyId", "MedicineId", "BatchId" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLines_Company_OrderLine",
                schema: "dbo",
                table: "GoodsReceiptLines",
                columns: new[] { "CompanyId", "PurchaseOrderLineId" });

            migrationBuilder.CreateIndex(
                name: "UX_GoodsReceiptLines_Receipt_Line_Batch",
                schema: "dbo",
                table: "GoodsReceiptLines",
                columns: new[] { "CompanyId", "GoodsReceiptId", "PurchaseOrderLineId", "BatchId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_Company_Order",
                schema: "dbo",
                table: "GoodsReceipts",
                columns: new[] { "CompanyId", "PurchaseOrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_Company_Supplier_Date",
                schema: "dbo",
                table: "GoodsReceipts",
                columns: new[] { "CompanyId", "SupplierId", "ReceivedDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_Company_Warehouse_Date",
                schema: "dbo",
                table: "GoodsReceipts",
                columns: new[] { "CompanyId", "WarehouseId", "ReceivedDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_CompanyId_InventoryTransactionId",
                schema: "dbo",
                table: "GoodsReceipts",
                columns: new[] { "CompanyId", "InventoryTransactionId" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_CreatedByUserId",
                schema: "dbo",
                table: "GoodsReceipts",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_GoodsReceipts_CompanyId_IdempotencyKey",
                schema: "dbo",
                table: "GoodsReceipts",
                columns: new[] { "CompanyId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_GoodsReceipts_CompanyId_ReceiptNumber",
                schema: "dbo",
                table: "GoodsReceipts",
                columns: new[] { "CompanyId", "ReceiptNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseAuditLogs_ChangedByUserId",
                schema: "dbo",
                table: "PurchaseAuditLogs",
                column: "ChangedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseAuditLogs_Company_Date",
                schema: "dbo",
                table: "PurchaseAuditLogs",
                columns: new[] { "CompanyId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseAuditLogs_CompanyId_GoodsReceiptId",
                schema: "dbo",
                table: "PurchaseAuditLogs",
                columns: new[] { "CompanyId", "GoodsReceiptId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseAuditLogs_CompanyId_PurchaseOrderId",
                schema: "dbo",
                table: "PurchaseAuditLogs",
                columns: new[] { "CompanyId", "PurchaseOrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseAuditLogs_Order_Date",
                schema: "dbo",
                table: "PurchaseAuditLogs",
                columns: new[] { "PurchaseOrderId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseAuditLogs_Receipt_Date",
                schema: "dbo",
                table: "PurchaseAuditLogs",
                columns: new[] { "GoodsReceiptId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderLines_Company_Medicine",
                schema: "dbo",
                table: "PurchaseOrderLines",
                columns: new[] { "CompanyId", "MedicineId" });

            migrationBuilder.CreateIndex(
                name: "UX_PurchaseOrderLines_Order_LineNumber",
                schema: "dbo",
                table: "PurchaseOrderLines",
                columns: new[] { "CompanyId", "PurchaseOrderId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_ApprovedByUserId",
                schema: "dbo",
                table: "PurchaseOrders",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_CancelledByUserId",
                schema: "dbo",
                table: "PurchaseOrders",
                column: "CancelledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_Company_Status_Date",
                schema: "dbo",
                table: "PurchaseOrders",
                columns: new[] { "CompanyId", "Status", "OrderDateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_Company_Supplier_Status",
                schema: "dbo",
                table: "PurchaseOrders",
                columns: new[] { "CompanyId", "SupplierId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_CreatedByUserId",
                schema: "dbo",
                table: "PurchaseOrders",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_PurchaseOrders_CompanyId_OrderNumber",
                schema: "dbo",
                table: "PurchaseOrders",
                columns: new[] { "CompanyId", "OrderNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GoodsReceiptLines",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PurchaseAuditLogs",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PurchaseDocumentCounters",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PurchaseOrderLines",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "GoodsReceipts",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "PurchaseOrders",
                schema: "dbo");

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 34, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 35, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 36, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 37, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 37, 4 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 34);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 35);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 36);

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 37);
        }
    }
}
