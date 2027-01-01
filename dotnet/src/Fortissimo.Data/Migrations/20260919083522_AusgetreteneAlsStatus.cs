using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <summary>
    /// Ausgetretene bekommen einen eigenen Mitgliedsstatus (Nutzerentscheidung vom
    /// 2026-09-19). Das Altsystem kannte nur "aktiv ja/nein", also wurde jeder
    /// Ausgetretene beim Import zum passiven Mitglied - 46 von 63 "passiven"
    /// Mitgliedern waren in Wahrheit ausgetreten, womit der Status nichts mehr aussagte.
    ///
    /// Diese Migration aendert kein Schema, nur Daten: Sie ist die einmalige Korrektur
    /// des Bestandes. Kuenftige Importe setzen den Status selbst richtig
    /// (<c>Abbildung.MitgliedsstatusLabel</c>), und gepflegt wird er danach von Hand.
    /// </summary>
    public partial class AusgetreteneAlsStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Den Statuswert gibt es in einer frisch aufgesetzten Datenbank schon (Seed),
            // in einer aus dem Altsystem uebernommenen nicht. Er kommt ans Ende der
            // gepflegten Reihenfolge, damit er "aktiv" nicht die Vorbelegung wegnimmt.
            migrationBuilder.Sql("""
                INSERT INTO "StammdatenWert" ("kategorieId", "wert", "sortierung", "aktiv")
                SELECT k."id",
                       'ausgetreten',
                       COALESCE((SELECT MAX(w."sortierung") FROM "StammdatenWert" w
                                 WHERE w."kategorieId" = k."id"), 0) + 10,
                       true
                FROM "StammdatenKategorie" k
                WHERE k."key" = 'mitgliedsstatus'
                  AND NOT EXISTS (SELECT 1 FROM "StammdatenWert" w
                                  WHERE w."kategorieId" = k."id" AND w."wert" = 'ausgetreten');
                """);

            // Das Austrittsdatum ist die Quelle der Wahrheit: Wer eines hat, ist ausgetreten.
            migrationBuilder.Sql("""
                UPDATE "Mitglied" m
                SET "mitgliedsstatusId" = w."id"
                FROM "StammdatenWert" w
                JOIN "StammdatenKategorie" k ON k."id" = w."kategorieId"
                WHERE k."key" = 'mitgliedsstatus'
                  AND w."wert" = 'ausgetreten'
                  AND m."austrittsdatum" IS NOT NULL
                  AND m."mitgliedsstatusId" <> w."id";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Bewusst leer. Welches Mitglied vor der Korrektur "aktiv" und welches "passiv"
            // hiess, steht nach dem UPDATE nirgends mehr - ein Rueckweg wuerde raten.
        }
    }
}
