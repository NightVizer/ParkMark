using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParkMark.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class SpotCreatedAtAndAdminActionKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at",
                table: "parking_spot",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "admin_action_kind_code",
                table: "admin_action_history_details",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "created_at",
                table: "parking_spot");

            migrationBuilder.DropColumn(
                name: "admin_action_kind_code",
                table: "admin_action_history_details");
        }
    }
}
