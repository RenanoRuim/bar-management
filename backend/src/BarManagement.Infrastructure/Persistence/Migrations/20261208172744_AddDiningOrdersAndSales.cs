using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDiningOrdersAndSales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "menu_dishes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    sale_price = table.Column<decimal>(type: "numeric", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_menu_dishes", x => x.id);
                    table.CheckConstraint("ck_menu_dishes_sale_price", "sale_price > 0");
                    table.ForeignKey(
                        name: "FK_menu_dishes_AspNetUsers_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_menu_dishes_AspNetUsers_updated_by_user_id",
                        column: x => x.updated_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "restaurant_tables",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_restaurant_tables", x => x.id);
                    table.ForeignKey(
                        name: "FK_restaurant_tables_AspNetUsers_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "dining_orders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    table_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_changed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    closed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    closed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dining_orders", x => x.id);
                    table.CheckConstraint("ck_dining_orders_closed_fields", "(status = 'Aberto' AND closed_at_utc IS NULL AND closed_by_user_id IS NULL) OR (status = 'Fechado' AND closed_at_utc IS NOT NULL AND closed_by_user_id IS NOT NULL)");
                    table.CheckConstraint("ck_dining_orders_status", "status IN ('Aberto', 'Fechado')");
                    table.ForeignKey(
                        name: "FK_dining_orders_AspNetUsers_closed_by_user_id",
                        column: x => x.closed_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_dining_orders_AspNetUsers_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_dining_orders_restaurant_tables_table_id",
                        column: x => x.table_id,
                        principalTable: "restaurant_tables",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: true),
                    menu_dish_id = table.Column<Guid>(type: "uuid", nullable: true),
                    stock_movement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_items", x => x.id);
                    table.CheckConstraint("ck_order_items_quantity", "quantity > 0");
                    table.CheckConstraint("ck_order_items_source", "(product_id IS NOT NULL AND menu_dish_id IS NULL AND stock_movement_id IS NOT NULL) OR (product_id IS NULL AND menu_dish_id IS NOT NULL AND stock_movement_id IS NULL)");
                    table.CheckConstraint("ck_order_items_unit_price", "unit_price > 0");
                    table.ForeignKey(
                        name: "FK_order_items_AspNetUsers_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_items_dining_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "dining_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_items_menu_dishes_menu_dish_id",
                        column: x => x.menu_dish_id,
                        principalTable: "menu_dishes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_items_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_items_stock_movements_stock_movement_id",
                        column: x => x.stock_movement_id,
                        principalTable: "stock_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    total = table.Column<decimal>(type: "numeric", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    closed_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reviewed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    reviewed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    review_reason = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sales", x => x.id);
                    table.CheckConstraint("ck_sales_review_fields", "(status = 'Pendente' AND reviewed_at_utc IS NULL AND reviewed_by_user_id IS NULL AND review_reason IS NULL) OR (status IN ('Validada', 'Devolvida') AND reviewed_at_utc IS NOT NULL AND reviewed_by_user_id IS NOT NULL AND review_reason IS NOT NULL)");
                    table.CheckConstraint("ck_sales_status", "status IN ('Pendente', 'Validada', 'Devolvida')");
                    table.CheckConstraint("ck_sales_total", "total > 0");
                    table.ForeignKey(
                        name: "FK_sales_AspNetUsers_closed_by_user_id",
                        column: x => x.closed_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_sales_AspNetUsers_reviewed_by_user_id",
                        column: x => x.reviewed_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_sales_dining_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "dining_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "order_item_adjustments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity_delta = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_item_adjustments", x => x.id);
                    table.CheckConstraint("ck_order_item_adjustments_delta", "quantity_delta < 0");
                    table.ForeignKey(
                        name: "FK_order_item_adjustments_AspNetUsers_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_item_adjustments_order_items_order_item_id",
                        column: x => x.order_item_id,
                        principalTable: "order_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_dining_orders_closed_by_user_id",
                table: "dining_orders",
                column: "closed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_dining_orders_created_by_user_id",
                table: "dining_orders",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_dining_orders_table_id_status",
                table: "dining_orders",
                columns: new[] { "table_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_menu_dishes_created_by_user_id",
                table: "menu_dishes",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_menu_dishes_updated_by_user_id",
                table: "menu_dishes",
                column: "updated_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_item_adjustments_created_by_user_id",
                table: "order_item_adjustments",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_item_adjustments_operation_id",
                table: "order_item_adjustments",
                column: "operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_order_item_adjustments_order_item_id",
                table: "order_item_adjustments",
                column: "order_item_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_items_created_by_user_id",
                table: "order_items",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_items_menu_dish_id",
                table: "order_items",
                column: "menu_dish_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_items_operation_id",
                table: "order_items",
                column: "operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_order_items_order_id",
                table: "order_items",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_items_product_id",
                table: "order_items",
                column: "product_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_items_stock_movement_id",
                table: "order_items",
                column: "stock_movement_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_restaurant_tables_created_by_user_id",
                table: "restaurant_tables",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_sales_closed_by_user_id",
                table: "sales",
                column: "closed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_sales_order_id",
                table: "sales",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "IX_sales_reviewed_by_user_id",
                table: "sales",
                column: "reviewed_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_sales_status",
                table: "sales",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "order_item_adjustments");

            migrationBuilder.DropTable(
                name: "sales");

            migrationBuilder.DropTable(
                name: "order_items");

            migrationBuilder.DropTable(
                name: "dining_orders");

            migrationBuilder.DropTable(
                name: "menu_dishes");

            migrationBuilder.DropTable(
                name: "restaurant_tables");
        }
    }
}
