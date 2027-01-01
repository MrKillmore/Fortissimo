using System;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:Dokumentart", "SPIELAUFTRAG,RECHNUNG")
                .Annotation("Npgsql:Enum:EinzelprobeStatus", "STATTFINDEND,AUSGEFALLEN")
                .Annotation("Npgsql:Enum:KundeStatus", "ERSTANFRAGE,KUNDE")
                .Annotation("Npgsql:Enum:NachrichtKanal", "PUSH,EMAIL")
                .Annotation("Npgsql:Enum:ProtokollBereich", "ANMELDUNG,BENUTZER,ERINNERUNGEN,NACHRICHTEN,MAIL,PUSH,SYSTEM")
                .Annotation("Npgsql:Enum:ProtokollStufe", "INFO,WARNUNG,FEHLER")
                .Annotation("Npgsql:Enum:RechnungStatus", "OFFEN,BEZAHLT,STORNIERT")
                .Annotation("Npgsql:Enum:Role", "ADMINISTRATOR,VERWALTUNG,MITGLIED,ZUSCHAUER")
                .Annotation("Npgsql:Enum:SpielauftragStatus", "ERSTELLT,VERSENDET,UNTERSCHRIEBEN")
                .Annotation("Npgsql:Enum:TerminStatus", "ANGEFRAGT,VERFUEGBARKEIT_WIRD_GEKLAERT,BESTAETIGT,DURCHGEFUEHRT,STORNIERT")
                .Annotation("Npgsql:Enum:Zahlungsart", "BAR,UEBERWEISUNG")
                .Annotation("Npgsql:Enum:ZusageStatus", "OFFEN,ZUGESAGT,ABGESAGT")
                .Annotation("Npgsql:Enum:ZustellStatus", "OFFEN,GESENDET,FEHLGESCHLAGEN,KEINE_ADRESSE");

            migrationBuilder.CreateTable(
                name: "Druckvorlage",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    dokumentart = table.Column<Dokumentart>(type: "\"Dokumentart\"", nullable: false),
                    einleitung = table.Column<string>(type: "text", nullable: true),
                    schluss = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Druckvorlage_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "Instrumententyp",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    wert = table.Column<string>(type: "text", nullable: false),
                    sortierung = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    aktiv = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Instrumententyp_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "Kunde",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    name = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<KundeStatus>(type: "\"KundeStatus\"", nullable: false, defaultValue: KundeStatus.ERSTANFRAGE),
                    ansprechpartner = table.Column<string>(type: "text", nullable: true),
                    strasse = table.Column<string>(type: "text", nullable: true),
                    plz = table.Column<string>(type: "text", nullable: true),
                    ort = table.Column<string>(type: "text", nullable: true),
                    telefon = table.Column<string>(type: "text", nullable: true),
                    email = table.Column<string>(type: "text", nullable: true),
                    standardAuftrittsort = table.Column<string>(type: "text", nullable: true),
                    standardAuftrittsortUhrzeit = table.Column<string>(type: "text", nullable: true),
                    standardTreffpunkt = table.Column<string>(type: "text", nullable: true),
                    standardTreffpunktUhrzeit = table.Column<string>(type: "text", nullable: true),
                    standardAblaufplan = table.Column<string>(type: "text", nullable: true),
                    standardDauerGesamtMinuten = table.Column<int>(type: "integer", nullable: true),
                    standardDauerAuftrittMinuten = table.Column<int>(type: "integer", nullable: true),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    altId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Kunde_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "Probenreihe",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    wert = table.Column<string>(type: "text", nullable: false),
                    wochentag = table.Column<int>(type: "integer", nullable: true),
                    startzeit = table.Column<string>(type: "text", nullable: true),
                    endzeit = table.Column<string>(type: "text", nullable: true),
                    probenort = table.Column<string>(type: "text", nullable: true),
                    sortierung = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    aktiv = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Probenreihe_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "Protokolleintrag",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    zeitpunkt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    stufe = table.Column<ProtokollStufe>(type: "\"ProtokollStufe\"", nullable: false),
                    bereich = table.Column<ProtokollBereich>(type: "\"ProtokollBereich\"", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    details = table.Column<string>(type: "text", nullable: true),
                    benutzer = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Protokolleintrag_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "StammdatenKategorie",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    key = table.Column<string>(type: "text", nullable: false),
                    label = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("StammdatenKategorie_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "Terminart",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    wert = table.Column<string>(type: "text", nullable: false),
                    sortierung = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    aktiv = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    preisvorschlagCent = table.Column<int>(type: "integer", nullable: true),
                    fuerStatistik = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Terminart_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "User",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    email = table.Column<string>(type: "text", nullable: false),
                    passwordHash = table.Column<string>(type: "text", nullable: false),
                    role = table.Column<Role>(type: "\"Role\"", nullable: false),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    aktiv = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    mussPasswortAendern = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    tokenVersion = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("User_pkey", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "Einzelprobe",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    probenreiheId = table.Column<int>(type: "integer", nullable: false),
                    datum = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false),
                    status = table.Column<EinzelprobeStatus>(type: "\"EinzelprobeStatus\"", nullable: false, defaultValue: EinzelprobeStatus.STATTFINDEND),
                    abweichenderProbenort = table.Column<string>(type: "text", nullable: true),
                    sonderausruestungsHinweis = table.Column<string>(type: "text", nullable: true),
                    probenplan = table.Column<string>(type: "text", nullable: true),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("Einzelprobe_pkey", x => x.id);
                    table.ForeignKey(
                        name: "Einzelprobe_probenreiheId_fkey",
                        column: x => x.probenreiheId,
                        principalTable: "Probenreihe",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StammdatenWert",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    kategorieId = table.Column<int>(type: "integer", nullable: false),
                    wert = table.Column<string>(type: "text", nullable: false),
                    sortierung = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    aktiv = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("StammdatenWert_pkey", x => x.id);
                    table.ForeignKey(
                        name: "StammdatenWert_kategorieId_fkey",
                        column: x => x.kategorieId,
                        principalTable: "StammdatenKategorie",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Termin",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    bezeichnung = table.Column<string>(type: "text", nullable: false),
                    datum = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false),
                    terminartId = table.Column<int>(type: "integer", nullable: false),
                    preisCent = table.Column<int>(type: "integer", nullable: true),
                    status = table.Column<TerminStatus>(type: "\"TerminStatus\"", nullable: false, defaultValue: TerminStatus.ANGEFRAGT),
                    oeffentlichSichtbar = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    auftrittsort = table.Column<string>(type: "text", nullable: true),
                    auftrittsortUhrzeit = table.Column<string>(type: "text", nullable: true),
                    treffpunkt = table.Column<string>(type: "text", nullable: true),
                    treffpunktUhrzeit = table.Column<string>(type: "text", nullable: true),
                    dauerGesamtMinuten = table.Column<int>(type: "integer", nullable: true),
                    dauerAuftrittMinuten = table.Column<int>(type: "integer", nullable: true),
                    ablaufplan = table.Column<string>(type: "text", nullable: true),
                    zusageAblaufdatum = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    kundeId = table.Column<int>(type: "integer", nullable: true),
                    erinnerungVorTerminGesendetAm = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    altId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Termin_pkey", x => x.id);
                    table.ForeignKey(
                        name: "Termin_kundeId_fkey",
                        column: x => x.kundeId,
                        principalTable: "Kunde",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "Termin_terminartId_fkey",
                        column: x => x.terminartId,
                        principalTable: "Terminart",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TerminartMindestbesetzung",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    terminartId = table.Column<int>(type: "integer", nullable: false),
                    instrumententypId = table.Column<int>(type: "integer", nullable: false),
                    stimme = table.Column<int>(type: "integer", nullable: false),
                    anzahl = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("TerminartMindestbesetzung_pkey", x => x.id);
                    table.ForeignKey(
                        name: "TerminartMindestbesetzung_instrumententypId_fkey",
                        column: x => x.instrumententypId,
                        principalTable: "Instrumententyp",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "TerminartMindestbesetzung_terminartId_fkey",
                        column: x => x.terminartId,
                        principalTable: "Terminart",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Nachricht",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    betreff = table.Column<string>(type: "text", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    kanaele = table.Column<NachrichtKanal[]>(type: "\"NachrichtKanal\"[]", nullable: true),
                    erstelltVonUserId = table.Column<int>(type: "integer", nullable: true),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    zustellungBeendetAm = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    zustellungGestartetAm = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    anhangDateiname = table.Column<string>(type: "text", nullable: true),
                    anhangInhalt = table.Column<string>(type: "text", nullable: true),
                    anhangMimeType = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Nachricht_pkey", x => x.id);
                    table.ForeignKey(
                        name: "Nachricht_erstelltVonUserId_fkey",
                        column: x => x.erstelltVonUserId,
                        principalTable: "User",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "PasswordResetToken",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    userId = table.Column<int>(type: "integer", nullable: false),
                    tokenHash = table.Column<string>(type: "text", nullable: false),
                    expiresAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false),
                    usedAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PasswordResetToken_pkey", x => x.id);
                    table.ForeignKey(
                        name: "PasswordResetToken_userId_fkey",
                        column: x => x.userId,
                        principalTable: "User",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PushAbo",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    userId = table.Column<int>(type: "integer", nullable: false),
                    endpoint = table.Column<string>(type: "text", nullable: false),
                    p256dh = table.Column<string>(type: "text", nullable: false),
                    auth = table.Column<string>(type: "text", nullable: false),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PushAbo_pkey", x => x.id);
                    table.ForeignKey(
                        name: "PushAbo_userId_fkey",
                        column: x => x.userId,
                        principalTable: "User",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Dateianhang",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    dateiname = table.Column<string>(type: "text", nullable: false),
                    mimeType = table.Column<string>(type: "text", nullable: false),
                    groesseBytes = table.Column<int>(type: "integer", nullable: false),
                    storageKey = table.Column<string>(type: "text", nullable: false),
                    kategorieId = table.Column<int>(type: "integer", nullable: false),
                    entityType = table.Column<string>(type: "text", nullable: true),
                    entityId = table.Column<int>(type: "integer", nullable: true),
                    hochgeladenVonUserId = table.Column<int>(type: "integer", nullable: true),
                    hochgeladenAm = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("Dateianhang_pkey", x => x.id);
                    table.ForeignKey(
                        name: "Dateianhang_hochgeladenVonUserId_fkey",
                        column: x => x.hochgeladenVonUserId,
                        principalTable: "User",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "Dateianhang_kategorieId_fkey",
                        column: x => x.kategorieId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InstrumententypVortragsart",
                columns: table => new
                {
                    instrumententypId = table.Column<int>(type: "integer", nullable: false),
                    vortragsartId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("InstrumententypVortragsart_pkey", x => new { x.instrumententypId, x.vortragsartId });
                    table.ForeignKey(
                        name: "InstrumententypVortragsart_instrumententypId_fkey",
                        column: x => x.instrumententypId,
                        principalTable: "Instrumententyp",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "InstrumententypVortragsart_vortragsartId_fkey",
                        column: x => x.vortragsartId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Mitglied",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    mitgliedsnummer = table.Column<string>(type: "text", nullable: true),
                    anredeId = table.Column<int>(type: "integer", nullable: true),
                    vorname = table.Column<string>(type: "text", nullable: false),
                    nachname = table.Column<string>(type: "text", nullable: false),
                    geschlechtId = table.Column<int>(type: "integer", nullable: true),
                    geburtsdatum = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    strasse = table.Column<string>(type: "text", nullable: true),
                    plz = table.Column<string>(type: "text", nullable: true),
                    ort = table.Column<string>(type: "text", nullable: true),
                    telefon = table.Column<string>(type: "text", nullable: true),
                    email = table.Column<string>(type: "text", nullable: true),
                    mitgliedsstatusId = table.Column<int>(type: "integer", nullable: false),
                    eintrittsdatum = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    austrittsdatum = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    registerId = table.Column<int>(type: "integer", nullable: true),
                    probenreiheId = table.Column<int>(type: "integer", nullable: true),
                    istAusbilder = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    userId = table.Column<int>(type: "integer", nullable: true),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    nimmtAnSpielterminenTeil = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    benachrichtigungPerEmail = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    altId = table.Column<long>(type: "bigint", nullable: true),
                    jackengroesseId = table.Column<int>(type: "integer", nullable: true),
                    hosengroesseId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Mitglied_pkey", x => x.id);
                    table.ForeignKey(
                        name: "Mitglied_anredeId_fkey",
                        column: x => x.anredeId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "Mitglied_geschlechtId_fkey",
                        column: x => x.geschlechtId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "Mitglied_hosengroesseId_fkey",
                        column: x => x.hosengroesseId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "Mitglied_jackengroesseId_fkey",
                        column: x => x.jackengroesseId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "Mitglied_mitgliedsstatusId_fkey",
                        column: x => x.mitgliedsstatusId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "Mitglied_probenreiheId_fkey",
                        column: x => x.probenreiheId,
                        principalTable: "Probenreihe",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "Mitglied_registerId_fkey",
                        column: x => x.registerId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "Mitglied_userId_fkey",
                        column: x => x.userId,
                        principalTable: "User",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Musikstueck",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    titel = table.Column<string>(type: "text", nullable: false),
                    komponist = table.Column<string>(type: "text", nullable: true),
                    genreId = table.Column<int>(type: "integer", nullable: true),
                    vortragsartId = table.Column<int>(type: "integer", nullable: false),
                    repertoire = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    schwierigkeitsgrad = table.Column<int>(type: "integer", nullable: true),
                    dauerMinuten = table.Column<int>(type: "integer", nullable: true),
                    taktart = table.Column<string>(type: "text", nullable: true),
                    tonart = table.Column<string>(type: "text", nullable: true),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    arrangeur = table.Column<string>(type: "text", nullable: true),
                    verlag = table.Column<string>(type: "text", nullable: true),
                    altId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Musikstueck_pkey", x => x.id);
                    table.ForeignKey(
                        name: "Musikstueck_genreId_fkey",
                        column: x => x.genreId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "Musikstueck_vortragsartId_fkey",
                        column: x => x.vortragsartId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TerminMindestbesetzung",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    terminId = table.Column<int>(type: "integer", nullable: false),
                    instrumententypId = table.Column<int>(type: "integer", nullable: false),
                    stimme = table.Column<int>(type: "integer", nullable: false),
                    anzahl = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("TerminMindestbesetzung_pkey", x => x.id);
                    table.ForeignKey(
                        name: "TerminMindestbesetzung_instrumententypId_fkey",
                        column: x => x.instrumententypId,
                        principalTable: "Instrumententyp",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "TerminMindestbesetzung_terminId_fkey",
                        column: x => x.terminId,
                        principalTable: "Termin",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Rechnung",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    terminId = table.Column<int>(type: "integer", nullable: false),
                    bruttoCent = table.Column<int>(type: "integer", nullable: false),
                    steuersatzProzent = table.Column<int>(type: "integer", nullable: false),
                    steuerbetragCent = table.Column<int>(type: "integer", nullable: false),
                    zahlungsart = table.Column<Zahlungsart>(type: "\"Zahlungsart\"", nullable: true),
                    status = table.Column<RechnungStatus>(type: "\"RechnungStatus\"", nullable: false, defaultValue: RechnungStatus.OFFEN),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    versendetAm = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    versendetAn = table.Column<string>(type: "text", nullable: true),
                    dateianhangId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Rechnung_pkey", x => x.id);
                    table.ForeignKey(
                        name: "Rechnung_dateianhangId_fkey",
                        column: x => x.dateianhangId,
                        principalTable: "Dateianhang",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "Rechnung_terminId_fkey",
                        column: x => x.terminId,
                        principalTable: "Termin",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Spielauftrag",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    terminId = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<SpielauftragStatus>(type: "\"SpielauftragStatus\"", nullable: false, defaultValue: SpielauftragStatus.ERSTELLT),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    versendetAm = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    versendetAn = table.Column<string>(type: "text", nullable: true),
                    dateianhangId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Spielauftrag_pkey", x => x.id);
                    table.ForeignKey(
                        name: "Spielauftrag_dateianhangId_fkey",
                        column: x => x.dateianhangId,
                        principalTable: "Dateianhang",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "Spielauftrag_terminId_fkey",
                        column: x => x.terminId,
                        principalTable: "Termin",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Vereinsdaten",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    name = table.Column<string>(type: "text", nullable: false),
                    strasse = table.Column<string>(type: "text", nullable: true),
                    plz = table.Column<string>(type: "text", nullable: true),
                    ort = table.Column<string>(type: "text", nullable: true),
                    telefon = table.Column<string>(type: "text", nullable: true),
                    email = table.Column<string>(type: "text", nullable: true),
                    webseite = table.Column<string>(type: "text", nullable: true),
                    steuernummer = table.Column<string>(type: "text", nullable: true),
                    ustIdNr = table.Column<string>(type: "text", nullable: true),
                    kleinunternehmer = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    bankName = table.Column<string>(type: "text", nullable: true),
                    iban = table.Column<string>(type: "text", nullable: true),
                    bic = table.Column<string>(type: "text", nullable: true),
                    vertretenDurch = table.Column<string>(type: "text", nullable: true),
                    logoDateianhangId = table.Column<int>(type: "integer", nullable: true),
                    aktualisiertAm = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false),
                    umsatzsteuerProzent = table.Column<int>(type: "integer", nullable: false, defaultValue: 7)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Vereinsdaten_pkey", x => x.id);
                    table.ForeignKey(
                        name: "Vereinsdaten_logoDateianhangId_fkey",
                        column: x => x.logoDateianhangId,
                        principalTable: "Dateianhang",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Ausruestungsgegenstand",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    ausruestungstypId = table.Column<int>(type: "integer", nullable: false),
                    instrumententypId = table.Column<int>(type: "integer", nullable: true),
                    auspraegung = table.Column<string>(type: "text", nullable: true),
                    inventarnummer = table.Column<string>(type: "text", nullable: true),
                    anschaffungsdatum = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    anschaffungspreisCent = table.Column<int>(type: "integer", nullable: true),
                    ausgegebenAnMitgliedId = table.Column<int>(type: "integer", nullable: true),
                    ausgabedatum = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    ausgemustert = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("Ausruestungsgegenstand_pkey", x => x.id);
                    table.ForeignKey(
                        name: "Ausruestungsgegenstand_ausgegebenAnMitgliedId_fkey",
                        column: x => x.ausgegebenAnMitgliedId,
                        principalTable: "Mitglied",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "Ausruestungsgegenstand_ausruestungstypId_fkey",
                        column: x => x.ausruestungstypId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "Ausruestungsgegenstand_instrumententypId_fkey",
                        column: x => x.instrumententypId,
                        principalTable: "Instrumententyp",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Erziehungsberechtigung",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    kindId = table.Column<int>(type: "integer", nullable: false),
                    erziehungsberechtigterId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Erziehungsberechtigung_pkey", x => x.id);
                    table.ForeignKey(
                        name: "Erziehungsberechtigung_erziehungsberechtigterId_fkey",
                        column: x => x.erziehungsberechtigterId,
                        principalTable: "Mitglied",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "Erziehungsberechtigung_kindId_fkey",
                        column: x => x.kindId,
                        principalTable: "Mitglied",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Instrumentenzuordnung",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    mitgliedId = table.Column<int>(type: "integer", nullable: false),
                    vortragsartId = table.Column<int>(type: "integer", nullable: false),
                    instrumententypId = table.Column<int>(type: "integer", nullable: false),
                    stimme = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("Instrumentenzuordnung_pkey", x => x.id);
                    table.ForeignKey(
                        name: "Instrumentenzuordnung_instrumententypId_fkey",
                        column: x => x.instrumententypId,
                        principalTable: "Instrumententyp",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "Instrumentenzuordnung_mitgliedId_fkey",
                        column: x => x.mitgliedId,
                        principalTable: "Mitglied",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "Instrumentenzuordnung_vortragsartId_fkey",
                        column: x => x.vortragsartId,
                        principalTable: "StammdatenWert",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NachrichtEmpfaenger",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    nachrichtId = table.Column<int>(type: "integer", nullable: false),
                    mitgliedId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("NachrichtEmpfaenger_pkey", x => x.id);
                    table.ForeignKey(
                        name: "NachrichtEmpfaenger_mitgliedId_fkey",
                        column: x => x.mitgliedId,
                        principalTable: "Mitglied",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "NachrichtEmpfaenger_nachrichtId_fkey",
                        column: x => x.nachrichtId,
                        principalTable: "Nachricht",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NachrichtZustellung",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    nachrichtId = table.Column<int>(type: "integer", nullable: false),
                    mitgliedId = table.Column<int>(type: "integer", nullable: false),
                    kanal = table.Column<NachrichtKanal>(type: "\"NachrichtKanal\"", nullable: false),
                    adresse = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<ZustellStatus>(type: "\"ZustellStatus\"", nullable: false, defaultValue: ZustellStatus.OFFEN),
                    fehlertext = table.Column<string>(type: "text", nullable: true),
                    versuchtAm = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: true),
                    createdAt = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("NachrichtZustellung_pkey", x => x.id);
                    table.ForeignKey(
                        name: "NachrichtZustellung_mitgliedId_fkey",
                        column: x => x.mitgliedId,
                        principalTable: "Mitglied",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "NachrichtZustellung_nachrichtId_fkey",
                        column: x => x.nachrichtId,
                        principalTable: "Nachricht",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProbenAnwesenheit",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    einzelprobeId = table.Column<int>(type: "integer", nullable: false),
                    mitgliedId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("ProbenAnwesenheit_pkey", x => x.id);
                    table.ForeignKey(
                        name: "ProbenAnwesenheit_einzelprobeId_fkey",
                        column: x => x.einzelprobeId,
                        principalTable: "Einzelprobe",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "ProbenAnwesenheit_mitgliedId_fkey",
                        column: x => x.mitgliedId,
                        principalTable: "Mitglied",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TerminAnwesenheit",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    terminId = table.Column<int>(type: "integer", nullable: false),
                    mitgliedId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("TerminAnwesenheit_pkey", x => x.id);
                    table.ForeignKey(
                        name: "TerminAnwesenheit_mitgliedId_fkey",
                        column: x => x.mitgliedId,
                        principalTable: "Mitglied",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "TerminAnwesenheit_terminId_fkey",
                        column: x => x.terminId,
                        principalTable: "Termin",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TerminZusage",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    terminId = table.Column<int>(type: "integer", nullable: false),
                    mitgliedId = table.Column<int>(type: "integer", nullable: false),
                    uuid = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<ZusageStatus>(type: "\"ZusageStatus\"", nullable: false, defaultValue: ZusageStatus.OFFEN)
                },
                constraints: table =>
                {
                    table.PrimaryKey("TerminZusage_pkey", x => x.id);
                    table.ForeignKey(
                        name: "TerminZusage_mitgliedId_fkey",
                        column: x => x.mitgliedId,
                        principalTable: "Mitglied",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "TerminZusage_terminId_fkey",
                        column: x => x.terminId,
                        principalTable: "Termin",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ZusageErinnerung",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.SerialColumn),
                    terminZusageId = table.Column<int>(type: "integer", nullable: false),
                    gesendetAm = table.Column<DateTime>(type: "timestamp(3) without time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("ZusageErinnerung_pkey", x => x.id);
                    table.ForeignKey(
                        name: "ZusageErinnerung_terminZusageId_fkey",
                        column: x => x.terminZusageId,
                        principalTable: "TerminZusage",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "Ausruestungsgegenstand_inventarnummer_key",
                table: "Ausruestungsgegenstand",
                column: "inventarnummer",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "Dateianhang_entityType_entityId_idx",
                table: "Dateianhang",
                columns: new[] { "entityType", "entityId" });

            migrationBuilder.CreateIndex(
                name: "Dateianhang_storageKey_key",
                table: "Dateianhang",
                column: "storageKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "Druckvorlage_dokumentart_key",
                table: "Druckvorlage",
                column: "dokumentart",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "Erziehungsberechtigung_kindId_erziehungsberechtigterId_key",
                table: "Erziehungsberechtigung",
                columns: new[] { "kindId", "erziehungsberechtigterId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "Instrumentenzuordnung_mitgliedId_vortragsartId_key",
                table: "Instrumentenzuordnung",
                columns: new[] { "mitgliedId", "vortragsartId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "Kunde_altId_key",
                table: "Kunde",
                column: "altId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "Mitglied_altId_key",
                table: "Mitglied",
                column: "altId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "Mitglied_mitgliedsnummer_key",
                table: "Mitglied",
                column: "mitgliedsnummer",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "Mitglied_userId_key",
                table: "Mitglied",
                column: "userId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "Musikstueck_altId_key",
                table: "Musikstueck",
                column: "altId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "NachrichtEmpfaenger_nachrichtId_mitgliedId_key",
                table: "NachrichtEmpfaenger",
                columns: new[] { "nachrichtId", "mitgliedId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "NachrichtZustellung_nachrichtId_idx",
                table: "NachrichtZustellung",
                column: "nachrichtId");

            migrationBuilder.CreateIndex(
                name: "PasswordResetToken_tokenHash_key",
                table: "PasswordResetToken",
                column: "tokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ProbenAnwesenheit_einzelprobeId_mitgliedId_key",
                table: "ProbenAnwesenheit",
                columns: new[] { "einzelprobeId", "mitgliedId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "Protokolleintrag_stufe_zeitpunkt_idx",
                table: "Protokolleintrag",
                columns: new[] { "stufe", "zeitpunkt" });

            migrationBuilder.CreateIndex(
                name: "Protokolleintrag_zeitpunkt_idx",
                table: "Protokolleintrag",
                column: "zeitpunkt");

            migrationBuilder.CreateIndex(
                name: "PushAbo_endpoint_key",
                table: "PushAbo",
                column: "endpoint",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "PushAbo_userId_idx",
                table: "PushAbo",
                column: "userId");

            migrationBuilder.CreateIndex(
                name: "Rechnung_terminId_key",
                table: "Rechnung",
                column: "terminId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "Spielauftrag_terminId_key",
                table: "Spielauftrag",
                column: "terminId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "StammdatenKategorie_key_key",
                table: "StammdatenKategorie",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "StammdatenWert_kategorieId_wert_key",
                table: "StammdatenWert",
                columns: new[] { "kategorieId", "wert" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "Termin_altId_key",
                table: "Termin",
                column: "altId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "TerminAnwesenheit_terminId_mitgliedId_key",
                table: "TerminAnwesenheit",
                columns: new[] { "terminId", "mitgliedId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "TerminZusage_terminId_mitgliedId_key",
                table: "TerminZusage",
                columns: new[] { "terminId", "mitgliedId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "TerminZusage_uuid_key",
                table: "TerminZusage",
                column: "uuid",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "User_email_key",
                table: "User",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ZusageErinnerung_terminZusageId_idx",
                table: "ZusageErinnerung",
                column: "terminZusageId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Ausruestungsgegenstand");

            migrationBuilder.DropTable(
                name: "Druckvorlage");

            migrationBuilder.DropTable(
                name: "Erziehungsberechtigung");

            migrationBuilder.DropTable(
                name: "InstrumententypVortragsart");

            migrationBuilder.DropTable(
                name: "Instrumentenzuordnung");

            migrationBuilder.DropTable(
                name: "Musikstueck");

            migrationBuilder.DropTable(
                name: "NachrichtEmpfaenger");

            migrationBuilder.DropTable(
                name: "NachrichtZustellung");

            migrationBuilder.DropTable(
                name: "PasswordResetToken");

            migrationBuilder.DropTable(
                name: "ProbenAnwesenheit");

            migrationBuilder.DropTable(
                name: "Protokolleintrag");

            migrationBuilder.DropTable(
                name: "PushAbo");

            migrationBuilder.DropTable(
                name: "Rechnung");

            migrationBuilder.DropTable(
                name: "Spielauftrag");

            migrationBuilder.DropTable(
                name: "TerminAnwesenheit");

            migrationBuilder.DropTable(
                name: "TerminartMindestbesetzung");

            migrationBuilder.DropTable(
                name: "TerminMindestbesetzung");

            migrationBuilder.DropTable(
                name: "Vereinsdaten");

            migrationBuilder.DropTable(
                name: "ZusageErinnerung");

            migrationBuilder.DropTable(
                name: "Nachricht");

            migrationBuilder.DropTable(
                name: "Einzelprobe");

            migrationBuilder.DropTable(
                name: "Instrumententyp");

            migrationBuilder.DropTable(
                name: "Dateianhang");

            migrationBuilder.DropTable(
                name: "TerminZusage");

            migrationBuilder.DropTable(
                name: "Mitglied");

            migrationBuilder.DropTable(
                name: "Termin");

            migrationBuilder.DropTable(
                name: "StammdatenWert");

            migrationBuilder.DropTable(
                name: "Probenreihe");

            migrationBuilder.DropTable(
                name: "User");

            migrationBuilder.DropTable(
                name: "Kunde");

            migrationBuilder.DropTable(
                name: "Terminart");

            migrationBuilder.DropTable(
                name: "StammdatenKategorie");
        }
    }
}
