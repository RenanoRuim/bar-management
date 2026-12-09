using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeparateStockSectorsAndInternalConsumptionReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_stock_movements_quantity",
                table: "stock_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_stock_movements_type_allowed",
                table: "stock_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_products_sale_price_positive",
                table: "products");

            migrationBuilder.DropCheckConstraint(
                name: "ck_products_type_allowed",
                table: "products");

            migrationBuilder.AddColumn<Guid>(
                name: "compensates_movement_id",
                table: "stock_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "exit_reason",
                table: "stock_movements",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "justification",
                table: "stock_movements",
                type: "text",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "type",
                table: "products",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<string>(
                name: "sector",
                table: "products",
                type: "text",
                nullable: false,
                defaultValue: "Bar");

            migrationBuilder.CreateTable(
                name: "internal_consumption_reviews",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    movement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    reviewed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    reviewed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    review_reason = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_internal_consumption_reviews", x => x.id);
                    table.CheckConstraint("ck_internal_consumption_reviews_review_fields", "(status = 'Pendente' AND reviewed_at_utc IS NULL AND reviewed_by_user_id IS NULL AND review_reason IS NULL) OR (status IN ('Aprovado', 'Rejeitado') AND reviewed_at_utc IS NOT NULL AND reviewed_by_user_id IS NOT NULL AND review_reason IS NOT NULL)");
                    table.CheckConstraint("ck_internal_consumption_reviews_status", "status IN ('Pendente', 'Aprovado', 'Rejeitado')");
                    table.ForeignKey(
                        name: "FK_internal_consumption_reviews_AspNetUsers_reviewed_by_user_id",
                        column: x => x.reviewed_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_internal_consumption_reviews_stock_movements_movement_id",
                        column: x => x.movement_id,
                        principalTable: "stock_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_compensates_movement_id",
                table: "stock_movements",
                column: "compensates_movement_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_stock_movements_exit_details",
                table: "stock_movements",
                sql: "(type = 'Retirada' AND (exit_reason IS NULL OR exit_reason IN ('Venda', 'ConsumoInterno', 'Perda')) AND compensates_movement_id IS NULL) OR (type = 'AjusteCompensatorio' AND exit_reason IS NULL AND compensates_movement_id IS NOT NULL AND justification IS NOT NULL) OR (type IN ('SaldoInicial', 'Entrada') AND exit_reason IS NULL AND compensates_movement_id IS NULL AND justification IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_stock_movements_quantity",
                table: "stock_movements",
                sql: "(type = 'SaldoInicial' AND quantity >= 0 AND quantity_after = quantity) OR (type IN ('Entrada', 'Retirada') AND quantity > 0 AND quantity_after >= 0) OR (type = 'AjusteCompensatorio' AND quantity <> 0 AND quantity_after >= 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_stock_movements_type_allowed",
                table: "stock_movements",
                sql: "type IN ('SaldoInicial', 'Entrada', 'Retirada', 'AjusteCompensatorio')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_commercial_fields_by_sector",
                table: "products",
                sql: "(sector = 'Bar' AND sale_price > 0 AND type IN ('Bebidas', 'Lanches', 'Doces')) OR (sector = 'Cozinha' AND sale_price IS NULL AND type IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_sector_allowed",
                table: "products",
                sql: "sector IN ('Bar', 'Cozinha')");

            migrationBuilder.CreateIndex(
                name: "IX_internal_consumption_reviews_movement_id",
                table: "internal_consumption_reviews",
                column: "movement_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_internal_consumption_reviews_reviewed_by_user_id",
                table: "internal_consumption_reviews",
                column: "reviewed_by_user_id");

            migrationBuilder.AddForeignKey(
                name: "FK_stock_movements_stock_movements_compensates_movement_id",
                table: "stock_movements",
                column: "compensates_movement_id",
                principalTable: "stock_movements",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_stock_movements_stock_movements_compensates_movement_id",
                table: "stock_movements");

            migrationBuilder.DropTable(
                name: "internal_consumption_reviews");

            migrationBuilder.DropIndex(
                name: "IX_stock_movements_compensates_movement_id",
                table: "stock_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_stock_movements_exit_details",
                table: "stock_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_stock_movements_quantity",
                table: "stock_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_stock_movements_type_allowed",
                table: "stock_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_products_commercial_fields_by_sector",
                table: "products");

            migrationBuilder.DropCheckConstraint(
                name: "ck_products_sector_allowed",
                table: "products");

            migrationBuilder.DropColumn(
                name: "compensates_movement_id",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "exit_reason",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "justification",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "sector",
                table: "products");

            migrationBuilder.AlterColumn<string>(
                name: "type",
                table: "products",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_stock_movements_quantity",
                table: "stock_movements",
                sql: "(type = 'SaldoInicial' AND quantity >= 0 AND quantity_after = quantity) OR (type IN ('Entrada', 'Retirada') AND quantity > 0 AND quantity_after >= 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_stock_movements_type_allowed",
                table: "stock_movements",
                sql: "type IN ('SaldoInicial', 'Entrada', 'Retirada')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_sale_price_positive",
                table: "products",
                sql: "sale_price > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_type_allowed",
                table: "products",
                sql: "type IN ('Bebidas', 'Lanches', 'Doces')");
        }
    }
}
