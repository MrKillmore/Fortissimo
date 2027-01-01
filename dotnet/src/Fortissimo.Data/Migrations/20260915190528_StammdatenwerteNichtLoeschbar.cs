using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    /// Stellt die sieben letzten `SET NULL`-Regeln auf Nachschlagetabellen um auf `RESTRICT`.
    ///
    /// Vorher konnte das Loeschen eines Stammdatenwerts die Spalte bei jedem betroffenen
    /// Mitglied, Musikstueck oder Ausruestungsgegenstand STILL leeren - die Beziehung waere
    /// weg gewesen, ohne Fehlermeldung und ohne Spur. Die uebrigen sieben Verweise auf
    /// `StammdatenWert` standen schon auf `RESTRICT`; die Regel war also uneinheitlich.
    ///
    /// Reine DDL: Es zieht kein Datensatz um, und kein Bestand wird angefasst. Die Falle aus
    /// den Migrationen zu v3.0.0/v3.1.0 (EF stellt DropColumn vor die Datenuebernahme) gibt
    /// es hier folglich nicht.
    ///
    /// `Ausruestungsgegenstand.instrumententypId` ist mitgenommen, obwohl es nicht auf
    /// `StammdatenWert` zeigt: `Instrumententyp` ist fachlich dieselbe Sache, und seine
    /// vier uebrigen Verweise standen bereits auf `RESTRICT`.
    ///
    /// Einen Stammdatenwert aus dem Angebot zu nehmen, geht weiterhin ueber `Aktiv` - das
    /// ist der vorgesehene Weg und laesst die bestehenden Verknuepfungen unberuehrt.
    public partial class StammdatenwerteNichtLoeschbar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "Ausruestungsgegenstand_instrumententypId_fkey",
                table: "Ausruestungsgegenstand");

            migrationBuilder.DropForeignKey(
                name: "Mitglied_anredeId_fkey",
                table: "Mitglied");

            migrationBuilder.DropForeignKey(
                name: "Mitglied_geschlechtId_fkey",
                table: "Mitglied");

            migrationBuilder.DropForeignKey(
                name: "Mitglied_hosengroesseId_fkey",
                table: "Mitglied");

            migrationBuilder.DropForeignKey(
                name: "Mitglied_jackengroesseId_fkey",
                table: "Mitglied");

            migrationBuilder.DropForeignKey(
                name: "Mitglied_registerId_fkey",
                table: "Mitglied");

            migrationBuilder.DropForeignKey(
                name: "Musikstueck_genreId_fkey",
                table: "Musikstueck");

            migrationBuilder.AddForeignKey(
                name: "Ausruestungsgegenstand_instrumententypId_fkey",
                table: "Ausruestungsgegenstand",
                column: "instrumententypId",
                principalTable: "Instrumententyp",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "Mitglied_anredeId_fkey",
                table: "Mitglied",
                column: "anredeId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "Mitglied_geschlechtId_fkey",
                table: "Mitglied",
                column: "geschlechtId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "Mitglied_hosengroesseId_fkey",
                table: "Mitglied",
                column: "hosengroesseId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "Mitglied_jackengroesseId_fkey",
                table: "Mitglied",
                column: "jackengroesseId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "Mitglied_registerId_fkey",
                table: "Mitglied",
                column: "registerId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "Musikstueck_genreId_fkey",
                table: "Musikstueck",
                column: "genreId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "Ausruestungsgegenstand_instrumententypId_fkey",
                table: "Ausruestungsgegenstand");

            migrationBuilder.DropForeignKey(
                name: "Mitglied_anredeId_fkey",
                table: "Mitglied");

            migrationBuilder.DropForeignKey(
                name: "Mitglied_geschlechtId_fkey",
                table: "Mitglied");

            migrationBuilder.DropForeignKey(
                name: "Mitglied_hosengroesseId_fkey",
                table: "Mitglied");

            migrationBuilder.DropForeignKey(
                name: "Mitglied_jackengroesseId_fkey",
                table: "Mitglied");

            migrationBuilder.DropForeignKey(
                name: "Mitglied_registerId_fkey",
                table: "Mitglied");

            migrationBuilder.DropForeignKey(
                name: "Musikstueck_genreId_fkey",
                table: "Musikstueck");

            migrationBuilder.AddForeignKey(
                name: "Ausruestungsgegenstand_instrumententypId_fkey",
                table: "Ausruestungsgegenstand",
                column: "instrumententypId",
                principalTable: "Instrumententyp",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "Mitglied_anredeId_fkey",
                table: "Mitglied",
                column: "anredeId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "Mitglied_geschlechtId_fkey",
                table: "Mitglied",
                column: "geschlechtId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "Mitglied_hosengroesseId_fkey",
                table: "Mitglied",
                column: "hosengroesseId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "Mitglied_jackengroesseId_fkey",
                table: "Mitglied",
                column: "jackengroesseId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "Mitglied_registerId_fkey",
                table: "Mitglied",
                column: "registerId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "Musikstueck_genreId_fkey",
                table: "Musikstueck",
                column: "genreId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
