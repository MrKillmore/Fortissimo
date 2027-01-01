using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class VereinsdatenNurEineZeile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "Vereinsdaten_nur_eine_zeile",
                table: "Vereinsdaten",
                sql: "\"id\" = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "Vereinsdaten_nur_eine_zeile",
                table: "Vereinsdaten");
        }
    }
}
