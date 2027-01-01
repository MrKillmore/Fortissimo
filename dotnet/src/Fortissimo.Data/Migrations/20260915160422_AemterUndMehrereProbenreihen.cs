using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class AemterUndMehrereProbenreihen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MitgliedAmt",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    mitgliedId = table.Column<int>(type: "integer", nullable: false),
                    amtId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("MitgliedAmt_pkey", x => x.id);
                    table.ForeignKey(
                        name: "MitgliedAmt_amtId_fkey",
                        column: x => x.amtId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "MitgliedAmt_mitgliedId_fkey",
                        column: x => x.mitgliedId,
                        principalTable: "Mitglied",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MitgliedProbenreihe",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    mitgliedId = table.Column<int>(type: "integer", nullable: false),
                    probenreiheId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("MitgliedProbenreihe_pkey", x => x.id);
                    table.ForeignKey(
                        name: "MitgliedProbenreihe_mitgliedId_fkey",
                        column: x => x.mitgliedId,
                        principalTable: "Mitglied",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "MitgliedProbenreihe_probenreiheId_fkey",
                        column: x => x.probenreiheId,
                        principalTable: "Probenreihe",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "MitgliedAmt_mitgliedId_amtId_key",
                table: "MitgliedAmt",
                columns: new[] { "mitgliedId", "amtId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "MitgliedProbenreihe_mitgliedId_probenreiheId_key",
                table: "MitgliedProbenreihe",
                columns: new[] { "mitgliedId", "probenreiheId" },
                unique: true);

            // ---------------------------------------------------------------------------
            // Datenuebernahme VOR dem Loeschen der beiden Spalten. Ohne diesen Block waere
            // die Migration ein Datenverlust: EF hat sie von sich aus an den Anfang
            // gestellt, weil es den fachlichen Zusammenhang nicht kennt.
            // ---------------------------------------------------------------------------

            // Jede bisherige Zuordnung wird eine Zeile der neuen Tabelle.
            migrationBuilder.Sql("""
                INSERT INTO "MitgliedProbenreihe" ("mitgliedId", "probenreiheId")
                SELECT m."id", m."probenreiheId" FROM "Mitglied" m WHERE m."probenreiheId" IS NOT NULL;
                """);

            // Die Kategorie kann fehlen (Bestandsdatenbank) - der Seed legt sie erst beim
            // naechsten Start an, gebraucht wird sie aber schon hier. Beides deshalb
            // idempotent, damit die Migration auch auf einer Datenbank laeuft, in der der
            // Seed schon war.
            migrationBuilder.Sql("""
                INSERT INTO "StammdatenKategorie" ("key", "label")
                SELECT 'aemter', 'Ämter'
                WHERE NOT EXISTS (SELECT 1 FROM "StammdatenKategorie" WHERE "key" = 'aemter');
                """);

            migrationBuilder.Sql("""
                INSERT INTO "StammdatenWert" ("kategorieId", "wert", "sortierung", "aktiv")
                SELECT k."id", 'Ausbilder', 5, true FROM "StammdatenKategorie" k
                WHERE k."key" = 'aemter'
                  AND NOT EXISTS (
                      SELECT 1 FROM "StammdatenWert" w WHERE w."kategorieId" = k."id" AND w."wert" = 'Ausbilder');
                """);

            // Wer das Haekchen trug, bekommt das Amt "Ausbilder".
            migrationBuilder.Sql("""
                INSERT INTO "MitgliedAmt" ("mitgliedId", "amtId")
                SELECT m."id", w."id"
                FROM "Mitglied" m
                CROSS JOIN "StammdatenWert" w
                JOIN "StammdatenKategorie" k ON k."id" = w."kategorieId"
                WHERE m."istAusbilder" = true AND k."key" = 'aemter' AND w."wert" = 'Ausbilder';
                """);

            migrationBuilder.DropForeignKey(
                name: "Mitglied_probenreiheId_fkey",
                table: "Mitglied");

            migrationBuilder.DropColumn(
                name: "istAusbilder",
                table: "Mitglied");

            migrationBuilder.DropColumn(
                name: "probenreiheId",
                table: "Mitglied");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "istAusbilder",
                table: "Mitglied",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "probenreiheId",
                table: "Mitglied",
                type: "integer",
                nullable: true);

            migrationBuilder.AddForeignKey(
                name: "Mitglied_probenreiheId_fkey",
                table: "Mitglied",
                column: "probenreiheId",
                principalTable: "Probenreihe",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            // Zurueck in die alten Spalten, soweit es geht. **Der Rueckweg verliert
            // Angaben**, und zwar unvermeidbar: Das alte Feld fasst nur EINE Probenreihe -
            // wer in zweien ist, behaelt die mit der kleinsten Id. Aemter ausser
            // "Ausbilder" haben im alten Modell gar keinen Platz.
            migrationBuilder.Sql("""
                UPDATE "Mitglied" m SET "probenreiheId" = (
                    SELECT MIN(z."probenreiheId") FROM "MitgliedProbenreihe" z WHERE z."mitgliedId" = m."id");
                """);

            migrationBuilder.Sql("""
                UPDATE "Mitglied" m SET "istAusbilder" = EXISTS (
                    SELECT 1 FROM "MitgliedAmt" z
                    JOIN "StammdatenWert" w ON w."id" = z."amtId"
                    JOIN "StammdatenKategorie" k ON k."id" = w."kategorieId"
                    WHERE z."mitgliedId" = m."id" AND k."key" = 'aemter' AND w."wert" = 'Ausbilder');
                """);

            migrationBuilder.DropTable(
                name: "MitgliedAmt");

            migrationBuilder.DropTable(
                name: "MitgliedProbenreihe");
        }
    }
}
