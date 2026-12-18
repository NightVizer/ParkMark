using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParkMark.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class MoveAnsweredAndBookingReminder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_scheduler_target_matches_job_type",
                table: "scheduler");

            migrationBuilder.InsertData(
                table: "notification_type",
                columns: new[] { "id", "name" },
                values: new object[] { new Guid("18fd7279-0f18-42e8-8db3-907c09c3658b"), "MoveAnswered" });

            migrationBuilder.InsertData(
                table: "scheduler_job_type",
                columns: new[] { "id", "name" },
                values: new object[] { new Guid("57d0b2c4-2fab-4899-ab3d-aaa0188b29f7"), "BookingReminder" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_scheduler_target_matches_job_type",
                table: "scheduler",
                sql: "num_nonnulls(booking_id, parking_spot_id, parking_id, notification_id) = 1\nAND (\n    (job_type_id = '0fb38c68-2966-4dae-b7e9-3ab4024aced9'::uuid AND booking_id IS NOT NULL)\n    OR (job_type_id = '35c5f597-c2d9-41f0-8ef7-431594fce3ef'::uuid AND parking_spot_id IS NOT NULL)\n    OR (job_type_id = '2da3db4a-62ad-4404-863c-874e904a3e96'::uuid AND parking_id IS NOT NULL)\n    OR (job_type_id = '8fdebae1-c80d-4184-a2b9-df76a376614a'::uuid AND notification_id IS NOT NULL)\n    OR (job_type_id = '57d0b2c4-2fab-4899-ab3d-aaa0188b29f7'::uuid AND booking_id IS NOT NULL)\n)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_scheduler_target_matches_job_type",
                table: "scheduler");

            // Строки новых видов без своих значений справочников существовать не могут: откат их удаляет.
            migrationBuilder.Sql(
                "DELETE FROM scheduler WHERE job_type_id = '57d0b2c4-2fab-4899-ab3d-aaa0188b29f7'::uuid;");
            migrationBuilder.Sql(
                "DELETE FROM scheduler WHERE notification_id IN (SELECT id FROM notification "
                + "WHERE notification_type_id = '18fd7279-0f18-42e8-8db3-907c09c3658b'::uuid);");
            migrationBuilder.Sql(
                "DELETE FROM notification WHERE notification_type_id = '18fd7279-0f18-42e8-8db3-907c09c3658b'::uuid;");

            migrationBuilder.DeleteData(
                table: "notification_type",
                keyColumn: "id",
                keyValue: new Guid("18fd7279-0f18-42e8-8db3-907c09c3658b"));

            migrationBuilder.DeleteData(
                table: "scheduler_job_type",
                keyColumn: "id",
                keyValue: new Guid("57d0b2c4-2fab-4899-ab3d-aaa0188b29f7"));

            migrationBuilder.AddCheckConstraint(
                name: "ck_scheduler_target_matches_job_type",
                table: "scheduler",
                sql: "num_nonnulls(booking_id, parking_spot_id, parking_id, notification_id) = 1\nAND (\n    (job_type_id = '0fb38c68-2966-4dae-b7e9-3ab4024aced9'::uuid AND booking_id IS NOT NULL)\n    OR (job_type_id = '35c5f597-c2d9-41f0-8ef7-431594fce3ef'::uuid AND parking_spot_id IS NOT NULL)\n    OR (job_type_id = '2da3db4a-62ad-4404-863c-874e904a3e96'::uuid AND parking_id IS NOT NULL)\n    OR (job_type_id = '8fdebae1-c80d-4184-a2b9-df76a376614a'::uuid AND notification_id IS NOT NULL)\n)");
        }
    }
}
