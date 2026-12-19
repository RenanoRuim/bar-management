using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDailyMenus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "daily_menus",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    menu_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    published_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    published_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_menus", x => x.id);
                    table.CheckConstraint("ck_daily_menus_status", "status IN ('Rascunho', 'Publicado')");
                    table.ForeignKey(
                        name: "FK_daily_menus_AspNetUsers_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_daily_menus_AspNetUsers_published_by_user_id",
                        column: x => x.published_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "daily_menu_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    daily_menu_id = table.Column<Guid>(type: "uuid", nullable: false),
                    dish_id = table.Column<Guid>(type: "uuid", nullable: false),
                    dish_name = table.Column<string>(type: "text", nullable: false),
                    price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    is_available = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_menu_items", x => x.id);
                    table.CheckConstraint("ck_daily_menu_items_order", "display_order >= 0");
                    table.CheckConstraint("ck_daily_menu_items_price", "price > 0");
                    table.ForeignKey(
                        name: "FK_daily_menu_items_daily_menus_daily_menu_id",
                        column: x => x.daily_menu_id,
                        principalTable: "daily_menus",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_daily_menu_items_menu_dishes_dish_id",
                        column: x => x.dish_id,
                        principalTable: "menu_dishes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_daily_menu_items_daily_menu_id_dish_id",
                table: "daily_menu_items",
                columns: new[] { "daily_menu_id", "dish_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_daily_menu_items_daily_menu_id_display_order",
                table: "daily_menu_items",
                columns: new[] { "daily_menu_id", "display_order" });

            migrationBuilder.CreateIndex(
                name: "IX_daily_menu_items_dish_id",
                table: "daily_menu_items",
                column: "dish_id");

            migrationBuilder.CreateIndex(
                name: "IX_daily_menus_created_by_user_id",
                table: "daily_menus",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_daily_menus_menu_date",
                table: "daily_menus",
                column: "menu_date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_daily_menus_published_by_user_id",
                table: "daily_menus",
                column: "published_by_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "daily_menu_items");

            migrationBuilder.DropTable(
                name: "daily_menus");
        }
    }
}
