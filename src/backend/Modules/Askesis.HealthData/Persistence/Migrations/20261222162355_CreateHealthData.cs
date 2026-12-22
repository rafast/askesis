using System;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Askesis.HealthData.Persistence.Migrations
{
    /// <inheritdoc />
    internal partial class CreateHealthData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "health_data");

            migrationBuilder.CreateTable(
                name: "activities",
                schema: "health_data",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "text", nullable: false),
                    external_id = table.Column<string>(type: "text", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    local_day = table.Column<DateOnly>(type: "date", nullable: false),
                    category = table.Column<string>(type: "text", nullable: false),
                    source_type = table.Column<string>(type: "text", nullable: false),
                    duration = table.Column<TimeSpan>(type: "interval", nullable: false),
                    average_heart_rate = table.Column<int>(type: "integer", nullable: true),
                    max_heart_rate = table.Column<int>(type: "integer", nullable: true),
                    reported_effort = table.Column<int>(type: "integer", nullable: true),
                    feel = table.Column<int>(type: "integer", nullable: true),
                    planned_workout = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    time_in_zones_zone1 = table.Column<TimeSpan>(type: "interval", nullable: true),
                    time_in_zones_zone2 = table.Column<TimeSpan>(type: "interval", nullable: true),
                    time_in_zones_zone3 = table.Column<TimeSpan>(type: "interval", nullable: true),
                    time_in_zones_zone4 = table.Column<TimeSpan>(type: "interval", nullable: true),
                    time_in_zones_zone5 = table.Column<TimeSpan>(type: "interval", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_activities", x => x.id);
                    table.CheckConstraint("ck_activities_feel", "feel BETWEEN 1 AND 5");
                    table.CheckConstraint("ck_activities_reported_effort", "reported_effort BETWEEN 0 AND 10");
                });

            migrationBuilder.CreateTable(
                name: "daily_metrics",
                schema: "health_data",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_day = table.Column<DateOnly>(type: "date", nullable: false),
                    metric = table.Column<string>(type: "text", nullable: false),
                    value = table.Column<double>(type: "double precision", nullable: false),
                    unit = table.Column<string>(type: "text", nullable: false),
                    source = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_metrics", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "raw_payloads",
                schema: "health_data",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "text", nullable: false),
                    endpoint = table.Column<string>(type: "text", nullable: false),
                    first_day = table.Column<DateOnly>(type: "date", nullable: false),
                    last_day = table.Column<DateOnly>(type: "date", nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    json = table.Column<JsonDocument>(type: "jsonb", nullable: true),
                    file = table.Column<byte[]>(type: "bytea", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_raw_payloads", x => x.id);
                    table.CheckConstraint("ck_raw_payloads_one_body", "num_nonnulls(json, file) = 1");
                });

            migrationBuilder.CreateTable(
                name: "strength_sets",
                schema: "health_data",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    exercise = table.Column<string>(type: "text", nullable: false),
                    repetitions = table.Column<int>(type: "integer", nullable: false),
                    weight_kg = table.Column<double>(type: "double precision", nullable: true),
                    duration = table.Column<TimeSpan>(type: "interval", nullable: false),
                    rest_after = table.Column<TimeSpan>(type: "interval", nullable: true),
                    planned_step = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_strength_sets", x => x.id);
                    table.ForeignKey(
                        name: "fk_strength_sets_activities_activity_id",
                        column: x => x.activity_id,
                        principalSchema: "health_data",
                        principalTable: "activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_activities_local_day",
                schema: "health_data",
                table: "activities",
                column: "local_day");

            migrationBuilder.CreateIndex(
                name: "ix_activities_source_external_id",
                schema: "health_data",
                table: "activities",
                columns: new[] { "source", "external_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_daily_metrics_local_day_metric_source",
                schema: "health_data",
                table: "daily_metrics",
                columns: new[] { "local_day", "metric", "source" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_strength_sets_activity_id_position",
                schema: "health_data",
                table: "strength_sets",
                columns: new[] { "activity_id", "position" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "daily_metrics",
                schema: "health_data");

            migrationBuilder.DropTable(
                name: "raw_payloads",
                schema: "health_data");

            migrationBuilder.DropTable(
                name: "strength_sets",
                schema: "health_data");

            migrationBuilder.DropTable(
                name: "activities",
                schema: "health_data");
        }
    }
}
