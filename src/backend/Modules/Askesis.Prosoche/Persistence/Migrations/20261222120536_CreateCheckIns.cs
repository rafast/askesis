using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Askesis.Prosoche.Persistence.Migrations
{
    /// <inheritdoc />
    internal partial class CreateCheckIns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "prosoche");

            migrationBuilder.CreateTable(
                name: "check_ins",
                schema: "prosoche",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    local_day = table.Column<DateOnly>(type: "date", nullable: false),
                    sleep_quality = table.Column<int>(type: "integer", nullable: false),
                    energy = table.Column<int>(type: "integer", nullable: false),
                    mood = table.Column<int>(type: "integer", nullable: false),
                    soreness = table.Column<string>(type: "text", nullable: false),
                    soreness_areas = table.Column<string[]>(type: "text[]", nullable: false),
                    pain = table.Column<string>(type: "text", nullable: false),
                    pain_areas = table.Column<string[]>(type: "text[]", nullable: false),
                    symptoms = table.Column<string[]>(type: "text[]", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_check_ins", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_check_ins_local_day",
                schema: "prosoche",
                table: "check_ins",
                column: "local_day",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "check_ins",
                schema: "prosoche");
        }
    }
}
