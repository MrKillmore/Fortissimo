using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class Jubilaeumsjahre : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int[]>(
                name: "jubilaeumsjahre",
                table: "Vereinsdaten",
                type: "integer[]",
                nullable: false,
                defaultValueSql: "'{5,10,25,50}'::integer[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "jubilaeumsjahre",
                table: "Vereinsdaten");
        }
    }
}
