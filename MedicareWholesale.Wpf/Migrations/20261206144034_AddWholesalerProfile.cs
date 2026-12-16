using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MedicareWholesale.Wpf.Migrations
{
    /// <inheritdoc />
    public partial class AddWholesalerProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Phase 3C: Wholesaler Profile (singleton) + Company relationship.
            // Safety notes:
            // - Additive only; no existing business records are deleted or modified except
            //   Companies.WholesalerProfileId is populated by DEFAULT 1 for existing rows.
            // - Existing Company Id=1 and MedicineId=1 are preserved.
            // - Seed inserts a single placeholder profile (Id=1, blank name) for setup.

            migrationBuilder.CreateTable(
                name: "WholesalerProfiles",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    WholesalerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OwnerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LogoPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    WhatsApp = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BusinessLicense = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TaxNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DefaultCurrency = table.Column<string>(type: "char(3)", fixedLength: true, maxLength: 3, nullable: false, defaultValue: "AFN"),
                    InvoiceFooter = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    AuthorizedSignaturePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Website = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WholesalerProfiles", x => x.Id);
                    table.CheckConstraint("CK_WholesalerProfiles_Singleton", "[Id] = 1");
                });

            // Seed the single unconfigured placeholder profile (Id=1).
            // Blank WholesalerName is intentional; the user configures it in the UI.
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM [dbo].[WholesalerProfiles] WHERE [Id] = 1)
BEGIN
    INSERT INTO [dbo].[WholesalerProfiles]
        ([Id], [WholesalerName], [DefaultCurrency], [IsActive], [CreatedAt])
    VALUES
        (1, N'', N'AFN', CAST(1 AS bit), SYSUTCDATETIME());
END
");

            migrationBuilder.AddColumn<int>(
                name: "WholesalerProfileId",
                schema: "dbo",
                table: "Companies",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateIndex(
                name: "IX_Companies_WholesalerProfileId",
                schema: "dbo",
                table: "Companies",
                column: "WholesalerProfileId");

            migrationBuilder.AddForeignKey(
                name: "FK_Companies_WholesalerProfiles_WholesalerProfileId",
                schema: "dbo",
                table: "Companies",
                column: "WholesalerProfileId",
                principalSchema: "dbo",
                principalTable: "WholesalerProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Rolls back Phase 3C objects only. Does not touch Medicines/Companies business rows.
            migrationBuilder.DropForeignKey(
                name: "FK_Companies_WholesalerProfiles_WholesalerProfileId",
                schema: "dbo",
                table: "Companies");

            migrationBuilder.DropIndex(
                name: "IX_Companies_WholesalerProfileId",
                schema: "dbo",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "WholesalerProfileId",
                schema: "dbo",
                table: "Companies");

            migrationBuilder.DropTable(
                name: "WholesalerProfiles",
                schema: "dbo");
        }
    }
}
