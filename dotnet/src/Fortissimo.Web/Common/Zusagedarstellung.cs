using Fortissimo.Shared;

namespace Fortissimo.Web.Common;

/// Die deutschen Beschriftungen der beiden Statuswerte, die an einer Zusage haengen - an
/// einer Stelle, damit Zusagenliste, Terminseite und Anwesenheitsliste dieselbe visuelle
/// Sprache sprechen.
public static class Zusagedarstellung
{
    /// In der Reihenfolge der Klappliste: erst die Zusagen, dann die Offenen, die Absagen
    /// ans Ende.
    public static readonly IReadOnlyList<ZusageStatus> Alle =
        [ZusageStatus.ZUGESAGT, ZusageStatus.OFFEN, ZusageStatus.ABGESAGT];

    /// In der Reihenfolge des fachlichen Fortgangs: angefragt, wird geklaert, bestaetigt,
    /// durchgefuehrt - und storniert ans Ende.
    public static readonly IReadOnlyList<TerminStatus> AlleTermin =
    [
        TerminStatus.ANGEFRAGT,
        TerminStatus.VERFUEGBARKEIT_WIRD_GEKLAERT,
        TerminStatus.BESTAETIGT,
        TerminStatus.DURCHGEFUEHRT,
        TerminStatus.ABGESCHLOSSEN,
        TerminStatus.STORNIERT,
    ];

    public static string Text(ZusageStatus status) => status switch
    {
        ZusageStatus.ZUGESAGT => "Zugesagt",
        ZusageStatus.ABGESAGT => "Abgesagt",
        _ => "Offen",
    };

    public static string Text(TerminStatus status) => status switch
    {
        TerminStatus.ANGEFRAGT => "Angefragt",
        TerminStatus.VERFUEGBARKEIT_WIRD_GEKLAERT => "Verfügbarkeit wird geklärt",
        TerminStatus.BESTAETIGT => "Bestätigt",
        TerminStatus.DURCHGEFUEHRT => "Durchgeführt",
        TerminStatus.ABGESCHLOSSEN => "Abgeschlossen",
        _ => "Storniert",
    };
}
