using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProbenAnwesenheitKaskade : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "ProbenAnwesenheit_einzelprobeId_fkey",
                table: "ProbenAnwesenheit");

            migrationBuilder.AddForeignKey(
                name: "ProbenAnwesenheit_einzelprobeId_fkey",
                table: "ProbenAnwesenheit",
                column: "einzelprobeId",
                principalTable: "Einzelprobe",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "ProbenAnwesenheit_einzelprobeId_fkey",
                table: "ProbenAnwesenheit");

            migrationBuilder.AddForeignKey(
                name: "ProbenAnwesenheit_einzelprobeId_fkey",
                table: "ProbenAnwesenheit",
                column: "einzelprobeId",
                principalTable: "Einzelprobe",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
