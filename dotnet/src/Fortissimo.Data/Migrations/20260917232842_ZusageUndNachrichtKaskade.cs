using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class ZusageUndNachrichtKaskade : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "NachrichtEmpfaenger_nachrichtId_fkey",
                table: "NachrichtEmpfaenger");

            migrationBuilder.DropForeignKey(
                name: "NachrichtZustellung_nachrichtId_fkey",
                table: "NachrichtZustellung");

            migrationBuilder.DropForeignKey(
                name: "ZusageErinnerung_terminZusageId_fkey",
                table: "ZusageErinnerung");

            migrationBuilder.AddForeignKey(
                name: "NachrichtEmpfaenger_nachrichtId_fkey",
                table: "NachrichtEmpfaenger",
                column: "nachrichtId",
                principalTable: "Nachricht",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "NachrichtZustellung_nachrichtId_fkey",
                table: "NachrichtZustellung",
                column: "nachrichtId",
                principalTable: "Nachricht",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "ZusageErinnerung_terminZusageId_fkey",
                table: "ZusageErinnerung",
                column: "terminZusageId",
                principalTable: "TerminZusage",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "NachrichtEmpfaenger_nachrichtId_fkey",
                table: "NachrichtEmpfaenger");

            migrationBuilder.DropForeignKey(
                name: "NachrichtZustellung_nachrichtId_fkey",
                table: "NachrichtZustellung");

            migrationBuilder.DropForeignKey(
                name: "ZusageErinnerung_terminZusageId_fkey",
                table: "ZusageErinnerung");

            migrationBuilder.AddForeignKey(
                name: "NachrichtEmpfaenger_nachrichtId_fkey",
                table: "NachrichtEmpfaenger",
                column: "nachrichtId",
                principalTable: "Nachricht",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "NachrichtZustellung_nachrichtId_fkey",
                table: "NachrichtZustellung",
                column: "nachrichtId",
                principalTable: "Nachricht",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "ZusageErinnerung_terminZusageId_fkey",
                table: "ZusageErinnerung",
                column: "terminZusageId",
                principalTable: "TerminZusage",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
