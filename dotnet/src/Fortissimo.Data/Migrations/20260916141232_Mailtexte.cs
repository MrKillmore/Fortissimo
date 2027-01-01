using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class Mailtexte : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "mailBetreff",
                table: "Druckvorlage",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "mailText",
                table: "Druckvorlage",
                type: "text",
                nullable: true);

            // Vorbelegung mit genau dem Text, der bis v3.1.14 fest im Code stand - nur mit
            // Platzhaltern statt eingesetzter Werte (Wunsch des Nutzers: "der jetzige text
            // sollte dort als vorlage schon vorbelegt werden"). Wortlaut siehe
            // Api/Kundenpost/Mailtextvorlage.cs; er steht hier ein zweites Mal, weil eine
            // Migration nicht auf Anwendungscode zugreifen darf - sie muss auch in Jahren
            // noch dasselbe tun, wenn der Code sich längst geändert hat.
            //
            // Nur setzen, wo noch nichts steht: Ein zweiter Lauf überschreibt nichts.
            migrationBuilder.Sql("""
                UPDATE "Druckvorlage"
                SET "mailBetreff" = COALESCE("mailBetreff", 'Spielauftrag: {termin} am {datum}'),
                    "mailText"    = COALESCE("mailText",
                        '{anrede}' || chr(10) || chr(10) ||
                        'anbei erhalten Sie den Spielauftrag für {termin} am {datum}.' || chr(10) || chr(10) ||
                        'Bitte senden Sie uns den unterschriebenen Auftrag zurück.' || chr(10) || chr(10) ||
                        'Mit freundlichen Grüßen' || chr(10) || '{verein}')
                WHERE "dokumentart" = 'SPIELAUFTRAG';
                """);

            migrationBuilder.Sql("""
                UPDATE "Druckvorlage"
                SET "mailBetreff" = COALESCE("mailBetreff", 'Rechnung: {termin} am {datum}'),
                    "mailText"    = COALESCE("mailText",
                        '{anrede}' || chr(10) || chr(10) ||
                        'anbei erhalten Sie die Rechnung für {termin} am {datum}.' || chr(10) || chr(10) ||
                        'Vielen Dank für Ihren Auftrag.' || chr(10) || chr(10) ||
                        'Mit freundlichen Grüßen' || chr(10) || '{verein}')
                WHERE "dokumentart" = 'RECHNUNG';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "mailBetreff",
                table: "Druckvorlage");

            migrationBuilder.DropColumn(
                name: "mailText",
                table: "Druckvorlage");
        }
    }
}
