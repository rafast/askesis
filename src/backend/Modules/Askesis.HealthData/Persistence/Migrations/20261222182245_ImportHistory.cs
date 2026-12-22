using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Askesis.HealthData.Persistence.Migrations
{
    /// <inheritdoc />
    internal partial class ImportHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "history_imports",
                schema: "health_data",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "text", nullable: false),
                    oldest_day = table.Column<DateOnly>(type: "date", nullable: false),
                    next_day = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_history_imports", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_raw_payloads_source_endpoint_first_day_last_day",
                schema: "health_data",
                table: "raw_payloads",
                columns: new[] { "source", "endpoint", "first_day", "last_day" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_history_imports_source",
                schema: "health_data",
                table: "history_imports",
                column: "source",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "history_imports",
                schema: "health_data");

            migrationBuilder.DropIndex(
                name: "ix_raw_payloads_source_endpoint_first_day_last_day",
                schema: "health_data",
                table: "raw_payloads");
        }
    }
}
