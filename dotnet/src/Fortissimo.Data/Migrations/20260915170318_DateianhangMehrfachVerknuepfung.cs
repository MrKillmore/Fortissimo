using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class DateianhangMehrfachVerknuepfung : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DateianhangVerknuepfung",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    dateianhangId = table.Column<int>(type: "integer", nullable: false),
                    entityType = table.Column<string>(type: "text", nullable: false),
                    entityId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("DateianhangVerknuepfung_pkey", x => x.id);
                    table.ForeignKey(
                        name: "DateianhangVerknuepfung_dateianhangId_fkey",
                        column: x => x.dateianhangId,
                        principalTable: "Dateianhang",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "DateianhangVerknuepfung_dateianhangId_entityType_entityId_key",
                table: "DateianhangVerknuepfung",
                columns: new[] { "dateianhangId", "entityType", "entityId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "DateianhangVerknuepfung_entityType_entityId_idx",
                table: "DateianhangVerknuepfung",
                columns: new[] { "entityType", "entityId" });

            // ---------------------------------------------------------------------------
            // Datenuebernahme VOR dem Loeschen der beiden Spalten. EF hat das Loeschen von
            // sich aus an den Anfang gestellt - so herum waere jeder bestehende
            // Dateibezug verloren gewesen.
            // ---------------------------------------------------------------------------
            migrationBuilder.Sql("""
                INSERT INTO "DateianhangVerknuepfung" ("dateianhangId", "entityType", "entityId")
                SELECT d."id", d."entityType", d."entityId" FROM "Dateianhang" d
                WHERE d."entityType" IS NOT NULL AND d."entityId" IS NOT NULL;
                """);

            migrationBuilder.DropIndex(
                name: "Dateianhang_entityType_entityId_idx",
                table: "Dateianhang");

            migrationBuilder.DropColumn(
                name: "entityId",
                table: "Dateianhang");

            migrationBuilder.DropColumn(
                name: "entityType",
                table: "Dateianhang");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "entityId",
                table: "Dateianhang",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "entityType",
                table: "Dateianhang",
                type: "text",
                nullable: true);

            // Zurueck in die alten Spalten, soweit es geht. **Der Rueckweg verliert
            // Angaben**: Das alte Modell fasst nur EINEN Bezug je Datei - haengt sie an
            // mehreren Datensaetzen, bleibt der mit der kleinsten Verknuepfungs-Id.
            migrationBuilder.Sql("""
                UPDATE "Dateianhang" d SET "entityType" = v."entityType", "entityId" = v."entityId"
                FROM (
                    SELECT DISTINCT ON ("dateianhangId") "dateianhangId", "entityType", "entityId"
                    FROM "DateianhangVerknuepfung" ORDER BY "dateianhangId", "id"
                ) v
                WHERE v."dateianhangId" = d."id";
                """);

            migrationBuilder.DropTable(
                name: "DateianhangVerknuepfung");

            migrationBuilder.CreateIndex(
                name: "Dateianhang_entityType_entityId_idx",
                table: "Dateianhang",
                columns: new[] { "entityType", "entityId" });
        }
    }
}
