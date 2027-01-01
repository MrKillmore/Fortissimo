using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class DateianhangLoeschregel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "Rechnung_dateianhangId_fkey",
                table: "Rechnung");

            migrationBuilder.DropForeignKey(
                name: "Spielauftrag_dateianhangId_fkey",
                table: "Spielauftrag");

            migrationBuilder.AddForeignKey(
                name: "Rechnung_dateianhangId_fkey",
                table: "Rechnung",
                column: "dateianhangId",
                principalTable: "Dateianhang",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "Spielauftrag_dateianhangId_fkey",
                table: "Spielauftrag",
                column: "dateianhangId",
                principalTable: "Dateianhang",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "Rechnung_dateianhangId_fkey",
                table: "Rechnung");

            migrationBuilder.DropForeignKey(
                name: "Spielauftrag_dateianhangId_fkey",
                table: "Spielauftrag");

            migrationBuilder.AddForeignKey(
                name: "Rechnung_dateianhangId_fkey",
                table: "Rechnung",
                column: "dateianhangId",
                principalTable: "Dateianhang",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "Spielauftrag_dateianhangId_fkey",
                table: "Spielauftrag",
                column: "dateianhangId",
                principalTable: "Dateianhang",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
