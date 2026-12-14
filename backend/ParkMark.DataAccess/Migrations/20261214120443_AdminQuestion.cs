using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParkMark.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AdminQuestion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "admin_question",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    parking_spot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    admin_action_id = table.Column<Guid>(type: "uuid", nullable: false),
                    history_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parking_day = table.Column<DateOnly>(type: "date", nullable: false),
                    occupancy_version = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    answer = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_admin_question", x => x.id);
                    table.CheckConstraint("ck_admin_question_answer_closed", "answer IS NULL OR closed_at IS NOT NULL");
                    table.CheckConstraint("ck_admin_question_times", "created_at >= occupancy_version AND (closed_at IS NULL OR closed_at >= created_at)");
                    table.ForeignKey(
                        name: "FK_admin_question_app_user_admin_user_id",
                        column: x => x.admin_user_id,
                        principalTable: "app_user",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_admin_question_app_user_owner_user_id",
                        column: x => x.owner_user_id,
                        principalTable: "app_user",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_admin_question_history_entry_history_id",
                        column: x => x.history_id,
                        principalTable: "history_entry",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_admin_question_parking_spot_parking_spot_id",
                        column: x => x.parking_spot_id,
                        principalTable: "parking_spot",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_admin_question_admin_user_id",
                table: "admin_question",
                column: "admin_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_question_history_id",
                table: "admin_question",
                column: "history_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_question_owner_user_id",
                table: "admin_question",
                column: "owner_user_id");

            migrationBuilder.CreateIndex(
                name: "ux_admin_question_open_spot",
                table: "admin_question",
                column: "parking_spot_id",
                unique: true,
                filter: "closed_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "admin_question");
        }
    }
}
