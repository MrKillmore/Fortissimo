using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class Rechnungsnummer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "rechnungsnummer",
                table: "Rechnung",
                type: "text",
                nullable: true);

            // Den Bestand nachtragen, BEVOR der Unique-Index entsteht: Sonst stuenden
            // mehrere Rechnungen mit NULL da. In PostgreSQL kollidieren NULLs zwar nicht,
            // aber eine Rechnung ohne Nummer waere ohnehin unbrauchbar - sie soll ja auf
            // dem Dokument stehen.
            //
            // Dieselbe Regel rueckwirkend: Termin-Id, dann dreistellig die laufende Nummer
            // der Rechnung zu diesem Termin, nach Anlagezeitpunkt geordnet. Heute ist je
            // Termin nur eine Rechnung moeglich (Rechnung_terminId_key), es kommt also
            // ueberall 001 heraus - die Zaehlung steht trotzdem hier, damit der Bestand zu
            // den kuenftigen Nummern passt, falls die Beschraenkung einmal faellt.
            migrationBuilder.Sql("""
                UPDATE "Rechnung" r
                SET "rechnungsnummer" = g."nummer"
                FROM (
                    SELECT id,
                           "terminId"::text
                             || lpad(ROW_NUMBER() OVER (PARTITION BY "terminId" ORDER BY "createdAt", id)::text, 3, '0')
                             AS "nummer"
                    FROM "Rechnung"
                ) g
                WHERE r.id = g.id;
                """);

            migrationBuilder.CreateIndex(
                name: "Rechnung_rechnungsnummer_key",
                table: "Rechnung",
                column: "rechnungsnummer",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "Rechnung_rechnungsnummer_key",
                table: "Rechnung");

            migrationBuilder.DropColumn(
                name: "rechnungsnummer",
                table: "Rechnung");
        }
    }
}
