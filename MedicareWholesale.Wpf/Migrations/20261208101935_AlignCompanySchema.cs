using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MedicareWholesale.Wpf.Migrations
{
    /// <inheritdoc />
    public partial class AlignCompanySchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Add NormalizedCompanyName as nullable first so existing rows are preserved
            // without a placeholder default value.
            migrationBuilder.AddColumn<string>(
                name: "NormalizedCompanyName",
                schema: "dbo",
                table: "Companies",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            // One-time deterministic backfill from the existing CompanyName.
            // CompanyName itself, and all historical columns, are left untouched.
            migrationBuilder.Sql(
                "UPDATE [dbo].[Companies] " +
                "SET [NormalizedCompanyName] = UPPER(LTRIM(RTRIM([CompanyName]))) " +
                "WHERE [NormalizedCompanyName] IS NULL;");

            // Enforce the application contract (200-character, required) after backfill.
            migrationBuilder.AlterColumn<string>(
                name: "NormalizedCompanyName",
                schema: "dbo",
                table: "Companies",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);

            // SQL Server generates rowversion values automatically for existing and new rows.
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "dbo",
                table: "Companies",
                type: "rowversion",
                rowVersion: true,
                nullable: false);

            // Nullable update timestamp; intentionally left NULL for existing rows.
            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                schema: "dbo",
                table: "Companies",
                type: "datetime2(3)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "dbo",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                schema: "dbo",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "NormalizedCompanyName",
                schema: "dbo",
                table: "Companies");
        }
    }
}
