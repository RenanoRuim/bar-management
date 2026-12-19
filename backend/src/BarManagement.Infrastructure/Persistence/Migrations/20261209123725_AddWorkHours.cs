using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BarManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkHours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "work_shifts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ended_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    end_operation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_shifts", x => x.id);
                    table.CheckConstraint("ck_work_shifts_closed_fields", "(status = 'Aberto' AND ended_at_utc IS NULL) OR (status IN ('Fechado', 'Corrigido') AND ended_at_utc IS NOT NULL)");
                    table.CheckConstraint("ck_work_shifts_status", "status IN ('Aberto', 'Fechado', 'Corrigido')");
                    table.ForeignKey(
                        name: "FK_work_shifts_AspNetUsers_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_shifts_AspNetUsers_employee_user_id",
                        column: x => x.employee_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_intervals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    shift_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ended_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    end_operation_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_intervals", x => x.id);
                    table.CheckConstraint("ck_work_intervals_order", "ended_at_utc IS NULL OR ended_at_utc >= started_at_utc");
                    table.CheckConstraint("ck_work_intervals_started", "started_at_utc IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_work_intervals_work_shifts_shift_id",
                        column: x => x.shift_id,
                        principalTable: "work_shifts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "work_shift_corrections",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    shift_id = table.Column<Guid>(type: "uuid", nullable: false),
                    interval_id = table.Column<Guid>(type: "uuid", nullable: true),
                    field_name = table.Column<string>(type: "text", nullable: false),
                    previous_value = table.Column<string>(type: "text", nullable: true),
                    new_value = table.Column<string>(type: "text", nullable: true),
                    corrected_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_shift_corrections", x => x.id);
                    table.ForeignKey(
                        name: "FK_work_shift_corrections_AspNetUsers_corrected_by_user_id",
                        column: x => x.corrected_by_user_id,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_shift_corrections_work_intervals_interval_id",
                        column: x => x.interval_id,
                        principalTable: "work_intervals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_work_shift_corrections_work_shifts_shift_id",
                        column: x => x.shift_id,
                        principalTable: "work_shifts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_work_intervals_end_operation_id",
                table: "work_intervals",
                column: "end_operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_work_intervals_operation_id",
                table: "work_intervals",
                column: "operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_work_intervals_shift_id_started_at_utc",
                table: "work_intervals",
                columns: new[] { "shift_id", "started_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_work_shift_corrections_corrected_by_user_id",
                table: "work_shift_corrections",
                column: "corrected_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_shift_corrections_interval_id",
                table: "work_shift_corrections",
                column: "interval_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_shift_corrections_operation_id",
                table: "work_shift_corrections",
                column: "operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_work_shift_corrections_shift_id",
                table: "work_shift_corrections",
                column: "shift_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_shifts_created_by_user_id",
                table: "work_shifts",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_work_shifts_employee_user_id_started_at_utc",
                table: "work_shifts",
                columns: new[] { "employee_user_id", "started_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_work_shifts_employee_user_id_status",
                table: "work_shifts",
                columns: new[] { "employee_user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_work_shifts_end_operation_id",
                table: "work_shifts",
                column: "end_operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_work_shifts_operation_id",
                table: "work_shifts",
                column: "operation_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "work_shift_corrections");

            migrationBuilder.DropTable(
                name: "work_intervals");

            migrationBuilder.DropTable(
                name: "work_shifts");
        }
    }
}
