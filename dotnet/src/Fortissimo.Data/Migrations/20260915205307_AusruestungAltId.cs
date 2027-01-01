using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class AusruestungAltId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "altId",
                table: "Ausruestungsgegenstand",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "Ausruestungsgegenstand_altId_key",
                table: "Ausruestungsgegenstand",
                column: "altId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "Ausruestungsgegenstand_altId_key",
                table: "Ausruestungsgegenstand");

            migrationBuilder.DropColumn(
                name: "altId",
                table: "Ausruestungsgegenstand");
        }
    }
}
