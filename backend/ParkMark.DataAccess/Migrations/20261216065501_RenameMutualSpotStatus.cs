using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParkMark.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class RenameMutualSpotStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "spot_state_status",
                keyColumn: "id",
                keyValue: new Guid("56eba99b-9d08-474d-a704-04a01dc4149a"),
                column: "name",
                value: "Mutual");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "spot_state_status",
                keyColumn: "id",
                keyValue: new Guid("56eba99b-9d08-474d-a704-04a01dc4149a"),
                column: "name",
                value: "Mutal");
        }
    }
}
