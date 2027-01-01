using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class ZeitplanOptionen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Zeitplanoption",
                columns: table => new
                {
                    lauf = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    option = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    wert = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Zeitplanoption_pkey", x => new { x.lauf, x.option });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Zeitplanoption");
        }
    }
}
