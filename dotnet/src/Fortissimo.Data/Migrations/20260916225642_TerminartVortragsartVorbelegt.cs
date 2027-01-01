using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// Belegt die Vortragsart jeder Terminart, die noch keine hat, mit "Marsch" vor.
    ///
    /// Ohne Vortragsart rechnet die Besetzungsuebersicht am Termin nicht - sie sagt dann nur,
    /// dass die Angabe fehlt. Statt siebzehn bestehende Terminarten von Hand nachzupflegen,
    /// setzt diese Migration einen Ausgangswert; die Ausnahmen aendert die Verwaltung danach
    /// in der Oberflaeche. Ausdrueckliche Entscheidung des Nutzers am 2026-09-17.
    public partial class TerminartVortragsartVorbelegt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Der Wert wird ueber Kategorie und Bezeichnung gesucht, nicht ueber eine feste
            // Id: Stammdaten sind je Installation angelegt und umbenennbar. Gibt es "Marsch"
            // nicht (umbenannt oder geloescht), laeuft die Migration folgenlos durch - der
            // EXISTS-Waechter verhindert, dass stattdessen NULL geschrieben wird.
            migrationBuilder.Sql("""
                UPDATE "Terminart"
                SET "vortragsartId" = (
                    SELECT w.id
                    FROM "StammdatenWert" w
                    JOIN "StammdatenKategorie" k ON k.id = w."kategorieId"
                    WHERE k.key = 'vortragsarten' AND w.wert = 'Marsch'
                    ORDER BY w.sortierung, w.id
                    LIMIT 1
                )
                WHERE "vortragsartId" IS NULL
                  AND EXISTS (
                    SELECT 1
                    FROM "StammdatenWert" w
                    JOIN "StammdatenKategorie" k ON k.id = w."kategorieId"
                    WHERE k.key = 'vortragsarten' AND w.wert = 'Marsch'
                  );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Bewusst leer. Welche Terminarten vor dem Lauf keine Vortragsart hatten, ist
            // danach nicht mehr bekannt - ein pauschales Zuruecksetzen auf NULL wuerde auch
            // die Zuordnungen loeschen, die die Verwaltung seither von Hand gesetzt hat. Wer
            // wirklich zurueck muss, geht ueber die vorige Migration; die entfernt die Spalte
            // ohnehin ganz.
        }
    }
}
