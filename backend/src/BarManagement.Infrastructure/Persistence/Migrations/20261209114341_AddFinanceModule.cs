using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BarManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFinanceModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "financial_categories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_categories", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "financial_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    competence_date_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    due_date_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cancelled_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    cancelled_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cancellation_reason = table.Column<string>(type: "text", nullable: true),
                    sale_id = table.Column<Guid>(type: "uuid", nullable: true),
                    supplier = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_entries", x => x.id);
                    table.CheckConstraint("ck_financial_entries_amount", "amount > 0");
                    table.CheckConstraint("ck_financial_entries_cancelled_fields", "(status <> 'Cancelado' AND cancelled_at_utc IS NULL AND cancelled_by_user_id IS NULL AND cancellation_reason IS NULL) OR (status = 'Cancelado' AND cancelled_at_utc IS NOT NULL AND cancelled_by_user_id IS NOT NULL AND cancellation_reason IS NOT NULL)");
                    table.CheckConstraint("ck_financial_entries_kind", "kind IN ('Receber', 'Pagar')");
                    table.CheckConstraint("ck_financial_entries_receivable_sale", "(kind = 'Pagar' AND sale_id IS NULL) OR (kind = 'Receber' AND sale_id IS NOT NULL)");
                    table.CheckConstraint("ck_financial_entries_status", "status IN ('Pendente', 'Parcial', 'Pago', 'Vencido', 'Cancelado')");
                    table.ForeignKey(
                        name: "FK_financial_entries_AspNetUsers_cancelled_by_user_id",
                        column: x => x.cancelled_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_entries_AspNetUsers_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_entries_AspNetUsers_updated_by_user_id",
                        column: x => x.updated_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_entries_financial_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "financial_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_entries_sales_sale_id",
                        column: x => x.sale_id,
                        principalTable: "sales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "financial_entry_adjustments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount_delta = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_entry_adjustments", x => x.id);
                    table.CheckConstraint("ck_financial_entry_adjustments_delta", "amount_delta <> 0");
                    table.ForeignKey(
                        name: "FK_financial_entry_adjustments_AspNetUsers_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_entry_adjustments_financial_entries_entry_id",
                        column: x => x.entry_id,
                        principalTable: "financial_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "financial_payments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    method = table.Column<string>(type: "text", nullable: false),
                    paid_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    estornado_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    estornado_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    estorno_reason = table.Column<string>(type: "text", nullable: true),
                    estorno_operation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    note = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_financial_payments", x => x.id);
                    table.CheckConstraint("ck_financial_payments_amount", "amount > 0");
                    table.CheckConstraint("ck_financial_payments_estorno_fields", "(status = 'Confirmado' AND estornado_at_utc IS NULL AND estornado_by_user_id IS NULL AND estorno_reason IS NULL AND estorno_operation_id IS NULL) OR (status = 'Estornado' AND estornado_at_utc IS NOT NULL AND estornado_by_user_id IS NOT NULL AND estorno_reason IS NOT NULL AND estorno_operation_id IS NOT NULL)");
                    table.CheckConstraint("ck_financial_payments_method", "method IN ('Dinheiro', 'PIX', 'CartaoDebito', 'CartaoCredito')");
                    table.CheckConstraint("ck_financial_payments_status", "status IN ('Confirmado', 'Estornado')");
                    table.ForeignKey(
                        name: "FK_financial_payments_AspNetUsers_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_payments_AspNetUsers_estornado_by_user_id",
                        column: x => x.estornado_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_financial_payments_financial_entries_entry_id",
                        column: x => x.entry_id,
                        principalTable: "financial_entries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "financial_categories",
                columns: new[] { "id", "is_active", "kind", "name" },
                values: new object[,]
                {
                    { new Guid("10000000-0000-0000-0000-000000000001"), true, "Receita", "Vendas" },
                    { new Guid("10000000-0000-0000-0000-000000000002"), true, "Receita", "Outras receitas" },
                    { new Guid("20000000-0000-0000-0000-000000000001"), true, "Despesa", "Operacionais" },
                    { new Guid("20000000-0000-0000-0000-000000000002"), true, "Despesa", "Administrativas" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_financial_categories_kind_name",
                table: "financial_categories",
                columns: new[] { "kind", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_financial_entries_cancelled_by_user_id",
                table: "financial_entries",
                column: "cancelled_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_financial_entries_category_id",
                table: "financial_entries",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "IX_financial_entries_created_by_user_id",
                table: "financial_entries",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_financial_entries_sale_id",
                table: "financial_entries",
                column: "sale_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_financial_entries_status",
                table: "financial_entries",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_financial_entries_updated_by_user_id",
                table: "financial_entries",
                column: "updated_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_financial_entry_adjustments_created_by_user_id",
                table: "financial_entry_adjustments",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_financial_entry_adjustments_entry_id",
                table: "financial_entry_adjustments",
                column: "entry_id");

            migrationBuilder.CreateIndex(
                name: "IX_financial_entry_adjustments_operation_id",
                table: "financial_entry_adjustments",
                column: "operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_financial_payments_created_by_user_id",
                table: "financial_payments",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_financial_payments_entry_id",
                table: "financial_payments",
                column: "entry_id");

            migrationBuilder.CreateIndex(
                name: "IX_financial_payments_estornado_by_user_id",
                table: "financial_payments",
                column: "estornado_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_financial_payments_estorno_operation_id",
                table: "financial_payments",
                column: "estorno_operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_financial_payments_operation_id",
                table: "financial_payments",
                column: "operation_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "financial_entry_adjustments");

            migrationBuilder.DropTable(
                name: "financial_payments");

            migrationBuilder.DropTable(
                name: "financial_entries");

            migrationBuilder.DropTable(
                name: "financial_categories");
        }
    }
}
