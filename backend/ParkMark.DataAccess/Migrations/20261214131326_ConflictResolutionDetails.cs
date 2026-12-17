using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParkMark.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class ConflictResolutionDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "correction_history_id",
                table: "occupancy_event_history_details",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "resolution_reason",
                table: "occupancy_event_history_details",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_history_details_correction_history_id",
                table: "occupancy_event_history_details",
                column: "correction_history_id");

            migrationBuilder.AddForeignKey(
                name: "FK_occupancy_event_history_details_history_entry_correction_hi~",
                table: "occupancy_event_history_details",
                column: "correction_history_id",
                principalTable: "history_entry",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_occupancy_event_history_details_history_entry_correction_hi~",
                table: "occupancy_event_history_details");

            migrationBuilder.DropIndex(
                name: "IX_occupancy_event_history_details_correction_history_id",
                table: "occupancy_event_history_details");

            migrationBuilder.DropColumn(
                name: "correction_history_id",
                table: "occupancy_event_history_details");

            migrationBuilder.DropColumn(
                name: "resolution_reason",
                table: "occupancy_event_history_details");
        }
    }
}
