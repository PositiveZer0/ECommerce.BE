using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ECommerce.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class ProductAudience : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Audience",
            table: "Products",
            type: "int",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_Products_Audience",
            table: "Products",
            sql: "[Audience] IS NULL OR [Audience] IN (1, 2, 3, 4)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_Products_Audience",
            table: "Products");

        migrationBuilder.DropColumn(
            name: "Audience",
            table: "Products");
    }
}
