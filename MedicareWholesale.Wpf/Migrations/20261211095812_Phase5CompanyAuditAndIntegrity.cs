using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MedicareWholesale.Wpf.Migrations
{
    /// <inheritdoc />
    public partial class Phase5CompanyAuditAndIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Preflight guards. All run inside the migration transaction, so any THROW aborts
            // the whole migration before a partial schema change is committed.
            migrationBuilder.Sql(@"
IF EXISTS (
    SELECT 1
    FROM dbo.Companies
    GROUP BY WholesalerProfileId, NormalizedCompanyName
    HAVING COUNT(*) > 1)
BEGIN
    ;THROW 51010, 'Cannot create the unique company-name index: duplicate normalized company names exist for the same wholesaler profile.', 1;
END;

IF EXISTS (SELECT 1 FROM dbo.Companies WHERE LEN(LTRIM(RTRIM([CompanyName]))) = 0)
BEGIN
    ;THROW 51011, 'Cannot add the non-empty company-name constraint: at least one company has a blank name.', 1;
END;

IF EXISTS (SELECT 1 FROM dbo.Companies WHERE [Currency] NOT IN (N'AFN', N'USD'))
BEGIN
    ;THROW 51012, 'Cannot add the currency check constraint: existing companies use an unsupported currency.', 1;
END;

IF EXISTS (SELECT 1 FROM dbo.Permissions WHERE [Id] = 20 OR [Code] = N'companies.deactivate')
BEGIN
    ;THROW 51013, 'Cannot seed permission 20: the permission id or code already exists.', 1;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE [Id] = 2 AND [Name] = N'Manager')
BEGIN
    ;THROW 51014, 'Cannot grant the company-deactivation permission: Manager role Id 2 was not found.', 1;
END;

IF EXISTS (SELECT 1 FROM dbo.RolePermissions WHERE [RoleId] = 2 AND [PermissionId] = 20)
BEGIN
    ;THROW 51015, 'Cannot grant permission 20 to Manager: the grant already exists.', 1;
END;
");

            migrationBuilder.CreateTable(
                name: "CompanyAuditLogs",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ChangedByUserId = table.Column<int>(type: "int", nullable: true),
                    ChangedByUsername = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CompanyAuditLogs_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalSchema: "dbo",
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "Name" },
                values: new object[] { 20, "companies.deactivate", "Activate / Deactivate Companies", "Activate / Deactivate Companies" });

            migrationBuilder.InsertData(
                schema: "dbo",
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[] { 20, 2 });

            migrationBuilder.CreateIndex(
                name: "UX_Companies_WholesalerProfileId_NormalizedCompanyName",
                schema: "dbo",
                table: "Companies",
                columns: new[] { "WholesalerProfileId", "NormalizedCompanyName" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Companies_CompanyName_NotEmpty",
                schema: "dbo",
                table: "Companies",
                sql: "LEN(LTRIM(RTRIM([CompanyName]))) > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Companies_Currency",
                schema: "dbo",
                table: "Companies",
                sql: "[Currency] IN (N'AFN', N'USD')");

            migrationBuilder.CreateIndex(
                name: "IX_CompanyAuditLogs_CompanyId_OccurredAtUtc",
                schema: "dbo",
                table: "CompanyAuditLogs",
                columns: new[] { "CompanyId", "OccurredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CompanyAuditLogs",
                schema: "dbo");

            migrationBuilder.DropIndex(
                name: "UX_Companies_WholesalerProfileId_NormalizedCompanyName",
                schema: "dbo",
                table: "Companies");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Companies_CompanyName_NotEmpty",
                schema: "dbo",
                table: "Companies");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Companies_Currency",
                schema: "dbo",
                table: "Companies");

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 20, 2 });

            migrationBuilder.DeleteData(
                schema: "dbo",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 20);
        }
    }
}
