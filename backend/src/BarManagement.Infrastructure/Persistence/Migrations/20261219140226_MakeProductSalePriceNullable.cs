using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MakeProductSalePriceNullable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_products_commercial_fields_by_sector",
                table: "products");

            migrationBuilder.AlterColumn<decimal>(
                name: "sale_price",
                table: "products",
                type: "numeric",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_commercial_fields_by_sector",
                table: "products",
                sql: "(sector = 'Bar' AND sale_price IS NOT NULL AND sale_price > 0 AND type IS NOT NULL AND type IN ('Bebidas', 'Lanches', 'Doces')) OR (sector = 'Cozinha' AND sale_price IS NULL AND type IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_products_commercial_fields_by_sector",
                table: "products");

            migrationBuilder.AlterColumn<decimal>(
                name: "sale_price",
                table: "products",
                type: "numeric",
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_commercial_fields_by_sector",
                table: "products",
                sql: "(sector = 'Bar' AND sale_price > 0 AND type IN ('Bebidas', 'Lanches', 'Doces')) OR (sector = 'Cozinha' AND sale_price IS NULL AND type IS NULL)");
        }
    }
}
