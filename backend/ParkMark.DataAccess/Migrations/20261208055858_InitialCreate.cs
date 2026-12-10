using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ParkMark.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "action_type",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_action_type", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "booking_status",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking_status", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "history_detail_kind",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_history_detail_kind", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "history_status_type",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_history_status_type", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notification_status",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_status", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notification_type",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification_type", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "occupancy_status",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_occupancy_status", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "parking",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    time_zone = table.Column<string>(type: "text", nullable: false),
                    alternative_address = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_parking", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "role",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "scheduler_job_type",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scheduler_job_type", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "scheduler_status",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scheduler_status", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "source_type",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_source_type", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "spot_state_status",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_spot_state_status", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "spot_tag",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_spot_tag", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sync_result",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sync_result", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_tag",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tag = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_tag", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "floor",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    parking_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_floor", x => x.id);
                    table.ForeignKey(
                        name: "FK_floor_parking_parking_id",
                        column: x => x.parking_id,
                        principalTable: "parking",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "app_user",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<string>(type: "text", nullable: false),
                    login = table.Column<string>(type: "text", nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: false),
                    first_name = table.Column<string>(type: "text", nullable: false),
                    last_name = table.Column<string>(type: "text", nullable: false),
                    middle_name = table.Column<string>(type: "text", nullable: true),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_app_user", x => x.id);
                    table.ForeignKey(
                        name: "FK_app_user_role_role_id",
                        column: x => x.role_id,
                        principalTable: "role",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "app_user_tag",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_tag_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_app_user_tag", x => new { x.user_id, x.user_tag_id });
                    table.ForeignKey(
                        name: "FK_app_user_tag_app_user_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_app_user_tag_user_tag_user_tag_id",
                        column: x => x.user_tag_id,
                        principalTable: "user_tag",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "history_entry",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    action_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    history_detail_kind = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    history_status_type = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_history_entry", x => x.id);
                    table.ForeignKey(
                        name: "FK_history_entry_action_type_action_type_id",
                        column: x => x.action_type_id,
                        principalTable: "action_type",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_history_entry_app_user_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_history_entry_history_detail_kind_history_detail_kind",
                        column: x => x.history_detail_kind,
                        principalTable: "history_detail_kind",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_history_entry_history_status_type_history_status_type",
                        column: x => x.history_status_type,
                        principalTable: "history_status_type",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "parking_spot",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    floor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "text", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    spot_state_status = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    occupied_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    questioned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    night_confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_parking_spot", x => x.id);
                    table.ForeignKey(
                        name: "FK_parking_spot_app_user_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_parking_spot_floor_floor_id",
                        column: x => x.floor_id,
                        principalTable: "floor",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_parking_spot_spot_state_status_spot_state_status",
                        column: x => x.spot_state_status,
                        principalTable: "spot_state_status",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "push_subscription",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    endpoint = table.Column<string>(type: "text", nullable: true),
                    p256dh = table.Column<string>(type: "text", nullable: true),
                    auth = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_push_subscription", x => x.id);
                    table.ForeignKey(
                        name: "FK_push_subscription_app_user_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "refresh_token",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    replaced_by_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_refresh_token", x => x.id);
                    table.ForeignKey(
                        name: "FK_refresh_token_app_user_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_refresh_token_refresh_token_replaced_by_id",
                        column: x => x.replaced_by_id,
                        principalTable: "refresh_token",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "notification",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    history_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notification_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    notification_status_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    body = table.Column<string>(type: "text", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true),
                    dedup_key = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    delivery_attempt = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notification", x => x.id);
                    table.ForeignKey(
                        name: "FK_notification_app_user_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_notification_history_entry_history_id",
                        column: x => x.history_id,
                        principalTable: "history_entry",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_notification_notification_status_notification_status_id",
                        column: x => x.notification_status_id,
                        principalTable: "notification_status",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_notification_notification_type_notification_type_id",
                        column: x => x.notification_type_id,
                        principalTable: "notification_type",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "admin_action_history_details",
                columns: table => new
                {
                    history_id = table.Column<Guid>(type: "uuid", nullable: false),
                    history_detail_kind = table.Column<Guid>(type: "uuid", nullable: false),
                    spot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    affected_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    spot_previous_state_status = table.Column<Guid>(type: "uuid", nullable: false),
                    spot_new_state_status = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_admin_action_history_details", x => x.history_id);
                    table.ForeignKey(
                        name: "FK_admin_action_history_details_app_user_affected_user_id",
                        column: x => x.affected_user_id,
                        principalTable: "app_user",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_admin_action_history_details_history_detail_kind_history_de~",
                        column: x => x.history_detail_kind,
                        principalTable: "history_detail_kind",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_admin_action_history_details_history_entry_history_id",
                        column: x => x.history_id,
                        principalTable: "history_entry",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_admin_action_history_details_parking_spot_spot_id",
                        column: x => x.spot_id,
                        principalTable: "parking_spot",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_admin_action_history_details_spot_state_status_spot_new_sta~",
                        column: x => x.spot_new_state_status,
                        principalTable: "spot_state_status",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_admin_action_history_details_spot_state_status_spot_previou~",
                        column: x => x.spot_previous_state_status,
                        principalTable: "spot_state_status",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "booking",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    parking_id = table.Column<Guid>(type: "uuid", nullable: false),
                    held_spot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    assigned_spot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    booking_status = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    exit_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    was_extended = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    end_reason_code = table.Column<string>(type: "text", nullable: true),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking", x => x.id);
                    table.ForeignKey(
                        name: "FK_booking_app_user_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_booking_booking_status_booking_status",
                        column: x => x.booking_status,
                        principalTable: "booking_status",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_booking_parking_parking_id",
                        column: x => x.parking_id,
                        principalTable: "parking",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_booking_parking_spot_assigned_spot_id",
                        column: x => x.assigned_spot_id,
                        principalTable: "parking_spot",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_booking_parking_spot_held_spot_id",
                        column: x => x.held_spot_id,
                        principalTable: "parking_spot",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "occupancy_event",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    parking_spot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occupancy_status = table.Column<Guid>(type: "uuid", nullable: false),
                    source_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sync_result_id = table.Column<Guid>(type: "uuid", nullable: true),
                    client_event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    server_received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    result_recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_occupancy_event", x => x.id);
                    table.CheckConstraint("ck_occupancy_event_result_pair", "(sync_result_id IS NULL) = (result_recorded_at IS NULL)");
                    table.CheckConstraint("ck_occupancy_event_result_time", "result_recorded_at IS NULL OR result_recorded_at >= server_received_at");
                    table.ForeignKey(
                        name: "FK_occupancy_event_app_user_user_id",
                        column: x => x.user_id,
                        principalTable: "app_user",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_occupancy_event_occupancy_status_occupancy_status",
                        column: x => x.occupancy_status,
                        principalTable: "occupancy_status",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_occupancy_event_parking_spot_parking_spot_id",
                        column: x => x.parking_spot_id,
                        principalTable: "parking_spot",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_occupancy_event_source_type_source_type_id",
                        column: x => x.source_type_id,
                        principalTable: "source_type",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_occupancy_event_sync_result_sync_result_id",
                        column: x => x.sync_result_id,
                        principalTable: "sync_result",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "parking_spot_tag",
                columns: table => new
                {
                    parking_spot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    spot_tag_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_parking_spot_tag", x => new { x.parking_spot_id, x.spot_tag_id });
                    table.ForeignKey(
                        name: "FK_parking_spot_tag_parking_spot_parking_spot_id",
                        column: x => x.parking_spot_id,
                        principalTable: "parking_spot",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_parking_spot_tag_spot_tag_spot_tag_id",
                        column: x => x.spot_tag_id,
                        principalTable: "spot_tag",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "booking_history_details",
                columns: table => new
                {
                    history_id = table.Column<Guid>(type: "uuid", nullable: false),
                    history_detail_kind = table.Column<Guid>(type: "uuid", nullable: false),
                    booking_id = table.Column<Guid>(type: "uuid", nullable: true),
                    previous_booking_status_id = table.Column<Guid>(type: "uuid", nullable: true),
                    new_booking_status_id = table.Column<Guid>(type: "uuid", nullable: true),
                    refusal_reason_code = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking_history_details", x => x.history_id);
                    table.ForeignKey(
                        name: "FK_booking_history_details_booking_booking_id",
                        column: x => x.booking_id,
                        principalTable: "booking",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_booking_history_details_booking_status_new_booking_status_id",
                        column: x => x.new_booking_status_id,
                        principalTable: "booking_status",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_booking_history_details_booking_status_previous_booking_sta~",
                        column: x => x.previous_booking_status_id,
                        principalTable: "booking_status",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_booking_history_details_history_detail_kind_history_detail_~",
                        column: x => x.history_detail_kind,
                        principalTable: "history_detail_kind",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_booking_history_details_history_entry_history_id",
                        column: x => x.history_id,
                        principalTable: "history_entry",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "scheduler",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    job_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<Guid>(type: "uuid", nullable: false),
                    booking_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notification_id = table.Column<Guid>(type: "uuid", nullable: true),
                    parking_id = table.Column<Guid>(type: "uuid", nullable: true),
                    parking_spot_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scheduler", x => x.id);
                    table.CheckConstraint("ck_scheduler_target_matches_job_type", "num_nonnulls(booking_id, parking_spot_id, parking_id, notification_id) = 1\nAND (\n    (job_type_id = '0fb38c68-2966-4dae-b7e9-3ab4024aced9'::uuid AND booking_id IS NOT NULL)\n    OR (job_type_id = '35c5f597-c2d9-41f0-8ef7-431594fce3ef'::uuid AND parking_spot_id IS NOT NULL)\n    OR (job_type_id = '2da3db4a-62ad-4404-863c-874e904a3e96'::uuid AND parking_id IS NOT NULL)\n    OR (job_type_id = '8fdebae1-c80d-4184-a2b9-df76a376614a'::uuid AND notification_id IS NOT NULL)\n)");
                    table.ForeignKey(
                        name: "FK_scheduler_booking_booking_id",
                        column: x => x.booking_id,
                        principalTable: "booking",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_scheduler_notification_notification_id",
                        column: x => x.notification_id,
                        principalTable: "notification",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_scheduler_parking_parking_id",
                        column: x => x.parking_id,
                        principalTable: "parking",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_scheduler_parking_spot_parking_spot_id",
                        column: x => x.parking_spot_id,
                        principalTable: "parking_spot",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_scheduler_scheduler_job_type_job_type_id",
                        column: x => x.job_type_id,
                        principalTable: "scheduler_job_type",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_scheduler_scheduler_status_status",
                        column: x => x.status,
                        principalTable: "scheduler_status",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "occupancy_event_history_details",
                columns: table => new
                {
                    history_id = table.Column<Guid>(type: "uuid", nullable: false),
                    history_detail_kind = table.Column<Guid>(type: "uuid", nullable: false),
                    occupancy_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    spot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    spot_previous_state_status = table.Column<Guid>(type: "uuid", nullable: false),
                    spot_new_state_status = table.Column<Guid>(type: "uuid", nullable: false),
                    resolves_history_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_occupancy_event_history_details", x => x.history_id);
                    table.ForeignKey(
                        name: "FK_occupancy_event_history_details_history_detail_kind_history~",
                        column: x => x.history_detail_kind,
                        principalTable: "history_detail_kind",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_occupancy_event_history_details_history_entry_history_id",
                        column: x => x.history_id,
                        principalTable: "history_entry",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_occupancy_event_history_details_history_entry_resolves_hist~",
                        column: x => x.resolves_history_id,
                        principalTable: "history_entry",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_occupancy_event_history_details_occupancy_event_occupancy_e~",
                        column: x => x.occupancy_event_id,
                        principalTable: "occupancy_event",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_occupancy_event_history_details_parking_spot_spot_id",
                        column: x => x.spot_id,
                        principalTable: "parking_spot",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_occupancy_event_history_details_spot_state_status_spot_new_~",
                        column: x => x.spot_new_state_status,
                        principalTable: "spot_state_status",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_occupancy_event_history_details_spot_state_status_spot_prev~",
                        column: x => x.spot_previous_state_status,
                        principalTable: "spot_state_status",
                        principalColumn: "id");
                });

            migrationBuilder.InsertData(
                table: "action_type",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("02043250-53ab-462b-98ec-2e45a18e855f"), "OfflineConflictDetected" },
                    { new Guid("13241e40-6152-41a3-bbae-be8d474ddab5"), "NightQuestioned" },
                    { new Guid("17faed89-87b8-4e5d-a6b5-fa4266ca3b1b"), "BookingCompleted" },
                    { new Guid("18eb21ac-df52-40ee-b2d3-31b5c3021e88"), "SpotReleased" },
                    { new Guid("3043b9e3-aa7a-40d0-9eae-e2c0e68d9b04"), "BookingCreated" },
                    { new Guid("58da45b8-28a3-446e-ab74-2486437c534f"), "BookingExtensionOffered" },
                    { new Guid("5e4d6626-af18-4d64-88b3-d6ad4900af7d"), "SpotOccupied" },
                    { new Guid("7cd0201e-0713-44ca-8250-de9714563f6a"), "NightConfirmed" },
                    { new Guid("860aac99-810d-44b0-957d-bdf4df1c2cc7"), "BookingCancelled" },
                    { new Guid("ad00a5c8-c72d-47c8-b220-b25e8a0d0cec"), "AdminCorrection" },
                    { new Guid("cf40c98a-7a9f-4c7b-a6bd-2c7350423a00"), "BookingAssigned" },
                    { new Guid("e2ebd728-3de5-4d2a-a68e-4a36beff9e75"), "BookingExpired" },
                    { new Guid("eb7ac655-9359-418f-90cc-78b239fe8d4c"), "OfflineConflictResolved" },
                    { new Guid("fcb97111-460f-493b-834f-7f47f2860e28"), "BookingExtended" }
                });

            migrationBuilder.InsertData(
                table: "booking_status",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("47b02d9b-ecae-4eff-9b94-1ef21669c1cc"), "Active" },
                    { new Guid("50b2e262-08e5-4e50-a4dd-a337f28405bb"), "Assigned" },
                    { new Guid("75f6dba1-8599-455d-8d7f-eb4b84012cdb"), "ExtensionOffered" },
                    { new Guid("aeb52886-6433-42de-9d04-eed21dffe1ae"), "Cancelled" },
                    { new Guid("cda0b0af-7b46-4604-95e4-bd5ce3e6b20a"), "Expired" },
                    { new Guid("cf08d3a2-238b-4152-a973-0b611dcf46f4"), "Completed" }
                });

            migrationBuilder.InsertData(
                table: "history_detail_kind",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("bf7d1dcc-8489-4ad0-9bbf-6df3912ceb71"), "AdminAction" },
                    { new Guid("ce86f4a8-821d-4556-b531-2335e72a912b"), "Booking" },
                    { new Guid("faea64bb-eb43-4af4-8ad6-eca31f18b39e"), "OccupancyEvent" }
                });

            migrationBuilder.InsertData(
                table: "history_status_type",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("267b22f3-df11-4d26-b675-2e26ef3d6987"), "Succeeded" },
                    { new Guid("34d9fd1f-955a-4eaf-9c08-fdf61a1517ac"), "Rejected" },
                    { new Guid("70215091-fc5f-4a3f-85cc-7dd05ff77a73"), "Conflict" }
                });

            migrationBuilder.InsertData(
                table: "notification_status",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("569224f7-0ce1-4730-8459-d8bb3d73b587"), "Read" },
                    { new Guid("859ceaf2-47b2-4ee4-8862-9fa0abc5a800"), "Pending" },
                    { new Guid("a50aa79b-596a-4d0e-a0a9-684960b4257e"), "Sent" },
                    { new Guid("beadf1b7-7d62-4c78-81be-6246138770f5"), "Undelivered" }
                });

            migrationBuilder.InsertData(
                table: "notification_type",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("360e7036-f273-4062-a438-99bbce8b8495"), "BookingExtensionOffered" },
                    { new Guid("3a353f9e-846e-44b0-9a94-a60c24638b10"), "BookingEnded" },
                    { new Guid("53b0a0b3-dcae-4391-add4-c1bb662ab05b"), "NightConfirmationRequested" },
                    { new Guid("81b18835-ca19-4ff2-aa70-b5ffa283df02"), "ConflictDetected" },
                    { new Guid("b73a8d48-0059-4e0d-b150-562e242da10f"), "BookingReminder" },
                    { new Guid("d42d54ee-4895-4580-a6c0-4d7f31298833"), "MoveRequested" },
                    { new Guid("e6a24a13-d9e7-4647-ad50-f455510b6287"), "ConflictResolved" },
                    { new Guid("f2570328-7710-4855-9f91-c52a260ad09c"), "SpotReleased" }
                });

            migrationBuilder.InsertData(
                table: "occupancy_status",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("2cb2b947-52f3-4f3f-82ba-c2a9237ad62b"), "Occupy" },
                    { new Guid("9cea2641-bc27-45be-af79-2a6192f35d8e"), "Release" }
                });

            migrationBuilder.InsertData(
                table: "role",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("93d57eda-e749-42bb-9bc1-f4ef72476090"), "Admin" },
                    { new Guid("fe9790c3-734d-4d85-9b4e-0ceda2f538d6"), "Employee" }
                });

            migrationBuilder.InsertData(
                table: "scheduler_job_type",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("0fb38c68-2966-4dae-b7e9-3ab4024aced9"), "BookingDeadline" },
                    { new Guid("2da3db4a-62ad-4404-863c-874e904a3e96"), "ParkingMidnight" },
                    { new Guid("35c5f597-c2d9-41f0-8ef7-431594fce3ef"), "SpotCheck" },
                    { new Guid("8fdebae1-c80d-4184-a2b9-df76a376614a"), "NotificationRetry" }
                });

            migrationBuilder.InsertData(
                table: "scheduler_status",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("50a4916a-2f44-44bb-b622-ab85b5695ae6"), "Pending" },
                    { new Guid("8ce7cbf5-4edd-4769-a7cf-93cabb5c7676"), "Handled" },
                    { new Guid("c985482b-2d56-44f6-8fae-a2e21cffc2bd"), "Cancel" }
                });

            migrationBuilder.InsertData(
                table: "source_type",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("1e90657b-e4f7-482a-859b-49dd7f56a563"), "Online" },
                    { new Guid("d7c31ce8-84cf-46aa-915d-e175f09ea82b"), "Offline" }
                });

            migrationBuilder.InsertData(
                table: "spot_state_status",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("56eba99b-9d08-474d-a704-04a01dc4149a"), "Mutal" },
                    { new Guid("64ec4ee4-c75d-41aa-8ac4-7c668d552aac"), "Occupied" },
                    { new Guid("767a18e3-d797-4d98-a1b9-6e66d9e6dbc2"), "Unavailable" },
                    { new Guid("b73e0923-4aed-4ebf-a81e-3c89e01ed0cf"), "Questioned" },
                    { new Guid("f59a8f69-ef54-40da-9d32-35fd346cfe36"), "Free" }
                });

            migrationBuilder.InsertData(
                table: "spot_tag",
                columns: new[] { "id", "code" },
                values: new object[,]
                {
                    { new Guid("7f16b2c8-1a43-4fd9-8be2-6ccc28fea157"), "invalid" },
                    { new Guid("e4b7f035-5962-4c0f-a39b-671e2dc8fd84"), "electric_vehicle_charging" }
                });

            migrationBuilder.InsertData(
                table: "sync_result",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { new Guid("4f6b8ca5-5a76-41e2-a8c0-637db605c049"), "Conflict" },
                    { new Guid("845bd6b3-c760-46ef-a09a-3bd0582f2c94"), "Accepted" },
                    { new Guid("b2c3ad56-6d3b-4fa8-bd71-f3579d60d2ce"), "Rejected" }
                });

            migrationBuilder.InsertData(
                table: "user_tag",
                columns: new[] { "id", "tag" },
                values: new object[,]
                {
                    { new Guid("a71c04e9-2bf3-4f85-9e18-7c624db0a356"), "Disability" },
                    { new Guid("d39e57b2-6a84-41cf-b305-f08d2e794c61"), "ElectricVehicle" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_admin_action_history_details_affected_user_id",
                table: "admin_action_history_details",
                column: "affected_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_action_history_details_history_detail_kind",
                table: "admin_action_history_details",
                column: "history_detail_kind");

            migrationBuilder.CreateIndex(
                name: "IX_admin_action_history_details_spot_id",
                table: "admin_action_history_details",
                column: "spot_id");

            migrationBuilder.CreateIndex(
                name: "IX_admin_action_history_details_spot_new_state_status",
                table: "admin_action_history_details",
                column: "spot_new_state_status");

            migrationBuilder.CreateIndex(
                name: "IX_admin_action_history_details_spot_previous_state_status",
                table: "admin_action_history_details",
                column: "spot_previous_state_status");

            migrationBuilder.CreateIndex(
                name: "IX_app_user_employee_id",
                table: "app_user",
                column: "employee_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_app_user_login",
                table: "app_user",
                column: "login",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_app_user_role_id",
                table: "app_user",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "IX_app_user_tag_user_tag_id",
                table: "app_user_tag",
                column: "user_tag_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_assigned_spot_id",
                table: "booking",
                column: "assigned_spot_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_booking_status",
                table: "booking",
                column: "booking_status");

            migrationBuilder.CreateIndex(
                name: "IX_booking_held_spot_id",
                table: "booking",
                column: "held_spot_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_parking_id",
                table: "booking",
                column: "parking_id");

            migrationBuilder.CreateIndex(
                name: "ux_booking_active_user_id",
                table: "booking",
                column: "user_id",
                unique: true,
                filter: "user_id IS NOT NULL\r\nAND booking_status IN ('47b02d9b-ecae-4eff-9b94-1ef21669c1cc'::uuid, '75f6dba1-8599-455d-8d7f-eb4b84012cdb'::uuid)");

            migrationBuilder.CreateIndex(
                name: "IX_booking_history_details_booking_id",
                table: "booking_history_details",
                column: "booking_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_history_details_history_detail_kind",
                table: "booking_history_details",
                column: "history_detail_kind");

            migrationBuilder.CreateIndex(
                name: "IX_booking_history_details_new_booking_status_id",
                table: "booking_history_details",
                column: "new_booking_status_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_history_details_previous_booking_status_id",
                table: "booking_history_details",
                column: "previous_booking_status_id");

            migrationBuilder.CreateIndex(
                name: "IX_floor_parking_id_number",
                table: "floor",
                columns: new[] { "parking_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_history_entry_action_type_id",
                table: "history_entry",
                column: "action_type_id");

            migrationBuilder.CreateIndex(
                name: "IX_history_entry_history_detail_kind",
                table: "history_entry",
                column: "history_detail_kind");

            migrationBuilder.CreateIndex(
                name: "IX_history_entry_history_status_type",
                table: "history_entry",
                column: "history_status_type");

            migrationBuilder.CreateIndex(
                name: "IX_history_entry_user_id",
                table: "history_entry",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_notification_history_id",
                table: "notification",
                column: "history_id");

            migrationBuilder.CreateIndex(
                name: "IX_notification_notification_status_id",
                table: "notification",
                column: "notification_status_id");

            migrationBuilder.CreateIndex(
                name: "IX_notification_notification_type_id",
                table: "notification",
                column: "notification_type_id");

            migrationBuilder.CreateIndex(
                name: "IX_notification_user_id_dedup_key",
                table: "notification",
                columns: new[] { "user_id", "dedup_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_client_event_id",
                table: "occupancy_event",
                column: "client_event_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_occupancy_status",
                table: "occupancy_event",
                column: "occupancy_status");

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_parking_spot_id",
                table: "occupancy_event",
                column: "parking_spot_id");

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_source_type_id",
                table: "occupancy_event",
                column: "source_type_id");

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_sync_result_id",
                table: "occupancy_event",
                column: "sync_result_id");

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_user_id",
                table: "occupancy_event",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_history_details_history_detail_kind",
                table: "occupancy_event_history_details",
                column: "history_detail_kind");

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_history_details_occupancy_event_id",
                table: "occupancy_event_history_details",
                column: "occupancy_event_id");

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_history_details_resolves_history_id",
                table: "occupancy_event_history_details",
                column: "resolves_history_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_history_details_spot_id",
                table: "occupancy_event_history_details",
                column: "spot_id");

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_history_details_spot_new_state_status",
                table: "occupancy_event_history_details",
                column: "spot_new_state_status");

            migrationBuilder.CreateIndex(
                name: "IX_occupancy_event_history_details_spot_previous_state_status",
                table: "occupancy_event_history_details",
                column: "spot_previous_state_status");

            migrationBuilder.CreateIndex(
                name: "IX_parking_spot_floor_id_number",
                table: "parking_spot",
                columns: new[] { "floor_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_parking_spot_spot_state_status",
                table: "parking_spot",
                column: "spot_state_status");

            migrationBuilder.CreateIndex(
                name: "IX_parking_spot_user_id",
                table: "parking_spot",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_parking_spot_tag_spot_tag_id",
                table: "parking_spot_tag",
                column: "spot_tag_id");

            migrationBuilder.CreateIndex(
                name: "IX_push_subscription_endpoint",
                table: "push_subscription",
                column: "endpoint",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_push_subscription_user_id",
                table: "push_subscription",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_refresh_token_replaced_by_id",
                table: "refresh_token",
                column: "replaced_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_refresh_token_token_hash",
                table: "refresh_token",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_refresh_token_user_id",
                table: "refresh_token",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_scheduler_job_type_id",
                table: "scheduler",
                column: "job_type_id");

            migrationBuilder.CreateIndex(
                name: "IX_scheduler_notification_id",
                table: "scheduler",
                column: "notification_id");

            migrationBuilder.CreateIndex(
                name: "IX_scheduler_parking_id",
                table: "scheduler",
                column: "parking_id");

            migrationBuilder.CreateIndex(
                name: "IX_scheduler_parking_spot_id",
                table: "scheduler",
                column: "parking_spot_id");

            migrationBuilder.CreateIndex(
                name: "IX_scheduler_status",
                table: "scheduler",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ux_scheduler_pending_booking_deadline",
                table: "scheduler",
                column: "booking_id",
                unique: true,
                filter: "booking_id IS NOT NULL\nAND job_type_id = '0fb38c68-2966-4dae-b7e9-3ab4024aced9'::uuid\nAND status = '50a4916a-2f44-44bb-b622-ab85b5695ae6'::uuid");

            migrationBuilder.CreateIndex(
                name: "IX_scheduler_job_type_name",
                table: "scheduler_job_type",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_spot_tag_code",
                table: "spot_tag",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_user_tag_tag",
                table: "user_tag",
                column: "tag",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "admin_action_history_details");

            migrationBuilder.DropTable(
                name: "app_user_tag");

            migrationBuilder.DropTable(
                name: "booking_history_details");

            migrationBuilder.DropTable(
                name: "occupancy_event_history_details");

            migrationBuilder.DropTable(
                name: "parking_spot_tag");

            migrationBuilder.DropTable(
                name: "push_subscription");

            migrationBuilder.DropTable(
                name: "refresh_token");

            migrationBuilder.DropTable(
                name: "scheduler");

            migrationBuilder.DropTable(
                name: "user_tag");

            migrationBuilder.DropTable(
                name: "occupancy_event");

            migrationBuilder.DropTable(
                name: "spot_tag");

            migrationBuilder.DropTable(
                name: "booking");

            migrationBuilder.DropTable(
                name: "notification");

            migrationBuilder.DropTable(
                name: "scheduler_job_type");

            migrationBuilder.DropTable(
                name: "scheduler_status");

            migrationBuilder.DropTable(
                name: "occupancy_status");

            migrationBuilder.DropTable(
                name: "source_type");

            migrationBuilder.DropTable(
                name: "sync_result");

            migrationBuilder.DropTable(
                name: "booking_status");

            migrationBuilder.DropTable(
                name: "parking_spot");

            migrationBuilder.DropTable(
                name: "history_entry");

            migrationBuilder.DropTable(
                name: "notification_status");

            migrationBuilder.DropTable(
                name: "notification_type");

            migrationBuilder.DropTable(
                name: "floor");

            migrationBuilder.DropTable(
                name: "spot_state_status");

            migrationBuilder.DropTable(
                name: "action_type");

            migrationBuilder.DropTable(
                name: "app_user");

            migrationBuilder.DropTable(
                name: "history_detail_kind");

            migrationBuilder.DropTable(
                name: "history_status_type");

            migrationBuilder.DropTable(
                name: "parking");

            migrationBuilder.DropTable(
                name: "role");
        }
    }
}
