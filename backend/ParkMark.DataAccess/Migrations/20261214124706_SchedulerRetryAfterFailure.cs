using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParkMark.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class SchedulerRetryAfterFailure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "failed_attempts",
                table: "scheduler",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "retry_after",
                table: "scheduler",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "failed_attempts",
                table: "scheduler");

            migrationBuilder.DropColumn(
                name: "retry_after",
                table: "scheduler");
        }
    }
}
