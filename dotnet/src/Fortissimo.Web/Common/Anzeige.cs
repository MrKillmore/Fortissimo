using System.Globalization;

namespace Fortissimo.Web.Common;

/// Datums- und Zeitangaben fuer die Anzeige - das Gegenstueck zu
/// `Fortissimo.Api.Common.Datumsformat` und `Common.Zeitzone` auf der Oberflaechenseite.
///
/// **Die Unterscheidung ist der ganze Punkt dieser Klasse:** Ein Kalenderdatum steht als
/// UTC-Mitternacht in der Datenbank (siehe ZeitstempelKonvention) und wird unveraendert
/// formatiert; ein Zeitstempel meint einen Augenblick und wird nach Europe/Berlin
/// umgerechnet. Wer beides gleich behandelt, verschiebt entweder jedes Kalenderdatum oder
/// zeigt jede kurz nach Mitternacht geschriebene Nachricht einen Tag zu frueh.
public static class Anzeige
{
    private static readonly CultureInfo De = new("de-DE");

    /// Die Zeitzonendatenbank ist in Blazor WebAssembly vorhanden, solange
    /// `InvariantTimezone` nicht gesetzt ist - es steht nirgends in den Projektdateien.
    /// Schlaegt der Aufruf dennoch fehl, ist das ein Konfigurationsfehler und soll
    /// auffallen, statt von einer festen Verschiebung verdeckt zu werden.
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    // -- Kalenderdatum: ohne Umrechnung -------------------------------------------------

    public static string Tagesdatum(DateTime datum) => datum.ToString("dd.MM.yyyy", De);

    public static string TagesdatumLang(DateTime datum) => datum.ToString("dddd, dd.MM.yyyy", De);

    /// "Sa, 19.09.2026" - der Wochentag abgekuerzt. Fuer die Terminkarte des
    /// Mitgliederbereichs: Dort steht Terminart, Datum und Dauer in EINER Zeile, und
    /// "Samstag" ausgeschrieben trieb sie auf 390px in einen Umbruch. Der Wochentag selbst
    /// bleibt drin - nach ihm planen die Leute, nicht nach dem Kalendertag.
    ///
    /// Punkt hinter dem Kuerzel entfaellt wie bei `Monat` und `WochentagKurz`; das Komma
    /// trennt hier schon.
    public static string TagesdatumKurz(DateTime datum) =>
        $"{WochentagKurz(datum)}, {Tagesdatum(datum)}";

    public static string Tag(DateTime datum) => datum.ToString("dd", De);

    /// Ohne Punkt: "Jun", nicht "Jun." - im Datumsblock der Terminkarte stoert er.
    public static string Monat(DateTime datum) => datum.ToString("MMM", De).TrimEnd('.');

    /// "Juni 2026" - die Ueberschrift einer Monatsgruppe in der Terminagenda. Ueber die
    /// feste Kultur `De`: ohne sie steht unter `LC_ALL=en_US.UTF-8` "June 2026" da.
    public static string MonatJahr(DateTime datum) => datum.ToString("MMMM yyyy", De);

    /// "Sa" - der Wochentag im Datumsblock einer Agendazeile. Ohne Punkt, wie `Monat`.
    public static string WochentagKurz(DateTime datum) => datum.ToString("ddd", De).TrimEnd('.');

    // -- Zeitstempel: nach Europe/Berlin ------------------------------------------------

    /// `SpecifyKind` statt Verlass auf den ankommenden Kind: Ein in einem Test von Hand
    /// gebauter Wert traegt haeufig Unspecified, meint hier aber denselben UTC-Zeitpunkt.
    public static DateTime NachBerlin(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Berlin);

    public static string Zeitpunkt(DateTime utc) => Tagesdatum(NachBerlin(utc));

    public static string ZeitpunktMitUhrzeit(DateTime utc) => NachBerlin(utc).ToString("dd.MM.yyyy, HH:mm", De);

    // -- Wochentage ---------------------------------------------------------------------

    private static readonly string[] Wochentage =
        ["Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag", "Sonntag"];

    /// Der Wochentag einer Probenreihe: 1 = Montag bis 7 = Sonntag; alles ausserhalb -
    /// auch "kein fester Wochentag" - ergibt einen Gedankenstrich.
    ///
    /// Hier und nicht auf der Seite `Probenreihen`: Deren Klassenname ist zugleich der
    /// Namensraum `Fortissimo.Shared.Probenreihen`, ein qualifizierter Zugriff liefe in
    /// CS0118.
    public static string Wochentag(int? tag) =>
        tag is >= 1 and <= 7 ? Wochentage[tag.Value - 1] : "–";

    // -- Betraege -----------------------------------------------------------------------

    /// Cent in einen deutschen Eurobetrag. Ueber `De`, nicht ueber die Umgebungskultur:
    /// Program.cs setzt de-DE als Standard, ein Test laeuft aber ohne Program.cs.
    ///
    /// **Der Preis ist brutto** (ermaessigter Satz, 7 %) - hier wird nichts aufgeschlagen
    /// und nichts herausgerechnet, das ist Sache der Rechnung.
    public static string Euro(int cent) => (cent / 100m).ToString("N2", De) + " €";

    /// Fuer nullbare Betragsspalten: kein Betrag heisst Gedankenstrich, nicht "0,00 €" -
    /// "nicht erfasst" und "kostenlos" sind zweierlei.
    public static string EuroOderStrich(int? cent) => cent is null ? "–" : Euro(cent.Value);
}
