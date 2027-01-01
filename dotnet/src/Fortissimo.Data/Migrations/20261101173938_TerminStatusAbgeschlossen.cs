using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fortissimo.Data.Migrations
{
    /// <inheritdoc />
    public partial class TerminStatusAbgeschlossen : Migration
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
                .Annotation("Npgsql:Enum:TerminStatus", "ANGEFRAGT,VERFUEGBARKEIT_WIRD_GEKLAERT,BESTAETIGT,DURCHGEFUEHRT,STORNIERT,ABGESCHLOSSEN")
                .Annotation("Npgsql:Enum:Zahlungsart", "BAR,UEBERWEISUNG")
                .Annotation("Npgsql:Enum:ZusageStatus", "OFFEN,ZUGESAGT,ABGESAGT")
                .Annotation("Npgsql:Enum:ZustellStatus", "OFFEN,GESENDET,FEHLGESCHLAGEN,KEINE_ADRESSE")
                .OldAnnotation("Npgsql:Enum:Dokumentart", "SPIELAUFTRAG,RECHNUNG")
                .OldAnnotation("Npgsql:Enum:EinzelprobeStatus", "STATTFINDEND,AUSGEFALLEN")
                .OldAnnotation("Npgsql:Enum:KundeStatus", "ERSTANFRAGE,KUNDE")
                .OldAnnotation("Npgsql:Enum:NachrichtKanal", "PUSH,EMAIL")
                .OldAnnotation("Npgsql:Enum:ProtokollBereich", "ANMELDUNG,BENUTZER,ERINNERUNGEN,NACHRICHTEN,MAIL,PUSH,SYSTEM")
                .OldAnnotation("Npgsql:Enum:ProtokollStufe", "INFO,WARNUNG,FEHLER")
                .OldAnnotation("Npgsql:Enum:RechnungStatus", "OFFEN,BEZAHLT,STORNIERT")
                .OldAnnotation("Npgsql:Enum:Role", "ADMINISTRATOR,VERWALTUNG,MITGLIED,ZUSCHAUER")
                .OldAnnotation("Npgsql:Enum:SpielauftragStatus", "ERSTELLT,VERSENDET,UNTERSCHRIEBEN")
                .OldAnnotation("Npgsql:Enum:TerminStatus", "ANGEFRAGT,VERFUEGBARKEIT_WIRD_GEKLAERT,BESTAETIGT,DURCHGEFUEHRT,STORNIERT")
                .OldAnnotation("Npgsql:Enum:Zahlungsart", "BAR,UEBERWEISUNG")
                .OldAnnotation("Npgsql:Enum:ZusageStatus", "OFFEN,ZUGESAGT,ABGESAGT")
                .OldAnnotation("Npgsql:Enum:ZustellStatus", "OFFEN,GESENDET,FEHLGESCHLAGEN,KEINE_ADRESSE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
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
                .Annotation("Npgsql:Enum:ZustellStatus", "OFFEN,GESENDET,FEHLGESCHLAGEN,KEINE_ADRESSE")
                .OldAnnotation("Npgsql:Enum:Dokumentart", "SPIELAUFTRAG,RECHNUNG")
                .OldAnnotation("Npgsql:Enum:EinzelprobeStatus", "STATTFINDEND,AUSGEFALLEN")
                .OldAnnotation("Npgsql:Enum:KundeStatus", "ERSTANFRAGE,KUNDE")
                .OldAnnotation("Npgsql:Enum:NachrichtKanal", "PUSH,EMAIL")
                .OldAnnotation("Npgsql:Enum:ProtokollBereich", "ANMELDUNG,BENUTZER,ERINNERUNGEN,NACHRICHTEN,MAIL,PUSH,SYSTEM")
                .OldAnnotation("Npgsql:Enum:ProtokollStufe", "INFO,WARNUNG,FEHLER")
                .OldAnnotation("Npgsql:Enum:RechnungStatus", "OFFEN,BEZAHLT,STORNIERT")
                .OldAnnotation("Npgsql:Enum:Role", "ADMINISTRATOR,VERWALTUNG,MITGLIED,ZUSCHAUER")
                .OldAnnotation("Npgsql:Enum:SpielauftragStatus", "ERSTELLT,VERSENDET,UNTERSCHRIEBEN")
                .OldAnnotation("Npgsql:Enum:TerminStatus", "ANGEFRAGT,VERFUEGBARKEIT_WIRD_GEKLAERT,BESTAETIGT,DURCHGEFUEHRT,STORNIERT,ABGESCHLOSSEN")
                .OldAnnotation("Npgsql:Enum:Zahlungsart", "BAR,UEBERWEISUNG")
                .OldAnnotation("Npgsql:Enum:ZusageStatus", "OFFEN,ZUGESAGT,ABGESAGT")
                .OldAnnotation("Npgsql:Enum:ZustellStatus", "OFFEN,GESENDET,FEHLGESCHLAGEN,KEINE_ADRESSE");
        }
    }
}
