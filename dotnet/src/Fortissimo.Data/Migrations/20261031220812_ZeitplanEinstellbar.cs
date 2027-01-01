using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class ZeitplanEinstellbar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Zeitplaneinstellung",
                columns: table => new
                {
                    schluessel = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    aktiv = table.Column<bool>(type: "boolean", nullable: true),
                    haeufigkeit = table.Column<string>(type: "text", nullable: true),
                    uhrzeit = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    wochentage = table.Column<int>(type: "integer", nullable: true),
                    tagImMonat = table.Column<int>(type: "integer", nullable: true),
                    intervallStunden = table.Column<int>(type: "integer", nullable: true),
                    letzterLauf = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    letzterLaufErfolgreich = table.Column<bool>(type: "boolean", nullable: true),
                    letzteMeldung = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Zeitplaneinstellung_pkey", x => x.schluessel);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Zeitplaneinstellung");
        }
    }
}
