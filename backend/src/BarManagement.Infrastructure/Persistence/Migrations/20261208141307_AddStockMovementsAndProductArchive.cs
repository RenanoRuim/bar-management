using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStockMovementsAndProductArchive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "products",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "stock_movements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    quantity_after = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_movements", x => x.id);
                    table.CheckConstraint("ck_stock_movements_quantity", "(type = 'SaldoInicial' AND quantity >= 0 AND quantity_after = quantity) OR (type IN ('Entrada', 'Retirada') AND quantity > 0 AND quantity_after >= 0)");
                    table.CheckConstraint("ck_stock_movements_type_allowed", "type IN ('SaldoInicial', 'Entrada', 'Retirada')");
                    table.ForeignKey(
                        name: "FK_stock_movements_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql(
                """
                INSERT INTO stock_movements
                    (id, product_id, operation_id, type, quantity, quantity_after, created_at_utc)
                SELECT
                    gen_random_uuid(),
                    id,
                    gen_random_uuid(),
                    'SaldoInicial',
                    quantity,
                    quantity,
                    now()
                FROM products;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_operation_id",
                table: "stock_movements",
                column: "operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_product_id",
                table: "stock_movements",
                column: "product_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "stock_movements");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "products");
        }
    }
}
