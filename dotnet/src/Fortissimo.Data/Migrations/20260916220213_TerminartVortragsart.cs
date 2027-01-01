using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class TerminartVortragsart : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "vortragsartId",
                table: "Terminart",
                type: "integer",
                nullable: true);

            migrationBuilder.AddForeignKey(
                name: "Terminart_vortragsartId_fkey",
                table: "Terminart",
                column: "vortragsartId",
                principalTable: "StammdatenWert",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "Terminart_vortragsartId_fkey",
                table: "Terminart");

            migrationBuilder.DropColumn(
                name: "vortragsartId",
                table: "Terminart");
        }
    }
}
