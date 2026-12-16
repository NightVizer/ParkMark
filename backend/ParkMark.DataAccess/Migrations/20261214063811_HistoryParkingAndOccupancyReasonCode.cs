using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParkMark.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class HistoryParkingAndOccupancyReasonCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "parking_spot",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<string>(
                name: "reason_code",
                table: "occupancy_event",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "parking_id",
                table: "history_entry",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Парковка в MVP одна: прежние записи истории относятся к ней.
            migrationBuilder.Sql(
                "UPDATE history_entry SET parking_id = (SELECT id FROM parking ORDER BY id LIMIT 1);");

            migrationBuilder.CreateIndex(
                name: "IX_history_entry_parking_id",
                table: "history_entry",
                column: "parking_id");

            migrationBuilder.AddForeignKey(
                name: "FK_history_entry_parking_parking_id",
                table: "history_entry",
                column: "parking_id",
                principalTable: "parking",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_history_entry_parking_parking_id",
                table: "history_entry");

            migrationBuilder.DropIndex(
                name: "IX_history_entry_parking_id",
                table: "history_entry");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "parking_spot");

            migrationBuilder.DropColumn(
                name: "reason_code",
                table: "occupancy_event");

            migrationBuilder.DropColumn(
                name: "parking_id",
                table: "history_entry");
        }
    }
}
