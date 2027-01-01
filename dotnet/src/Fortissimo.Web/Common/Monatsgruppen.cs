using Fortissimo.Shared.Termine;

namespace Fortissimo.Web.Common;

/// Eine Monatsgruppe der Terminagenda. `Schluessel` ist sortier- und vergleichbar
/// ("2026-06"), `Titel` die Anzeige ("Juni 2026").
public sealed record Monatsgruppe(string Schluessel, string Titel, IReadOnlyList<TerminMitZusagenDto> Termine);

/// Gruppiert die Termine eines Jahres nach Monat, in Datumsreihenfolge.
///
/// **Leere Monate entstehen gar nicht erst** - der Winter eines Spielmannszugs nimmt so
/// keinen Platz.
///
/// **Ohne jede Zeitzonenumrechnung**, und das ist der ganze Punkt: `Termin.Datum` ist ein
/// Kalendertag und steht als UTC-Mitternacht in der Datenbank (ZeitstempelKonvention);
/// `System.Text.Json` liefert ihn mit `Kind=Utc` und unveraendertem Wert, unabhaengig von
/// der Zeitzone des Browsers. `.Year` und `.Month` sind damit der Kalendertag selbst -
/// solange niemand `Anzeige.NachBerlin` dazwischenschiebt. Genau das haelt
/// `MonatsgruppenTests.Ein_Silvestertermin_bleibt_im_Dezember` fest.
public static class Monatsgruppen
{
    public static string Schluessel(DateTime datum) => $"{datum.Year:D4}-{datum.Month:D2}";

    public static IReadOnlyList<Monatsgruppe> NachMonat(IEnumerable<TerminMitZusagenDto> termine) =>
    [
        .. termine
            .OrderBy(t => t.Datum)
            .GroupBy(t => (t.Datum.Year, t.Datum.Month))
            .Select(g => new Monatsgruppe(Schluessel(g.First().Datum), Anzeige.MonatJahr(g.First().Datum), [.. g])),
    ];

    /// Der Monat, der beim Oeffnen hervorgehoben wird.
    ///
    /// `UtcNow` und nicht `Now`: Zwischen 00:00 und 02:00 Berliner Zeit liegt `UtcNow` am
    /// Monatsersten noch im Vormonat - folgenlos, weil die Hervorhebung eine Lesehilfe ist
    /// und keine Auskunft. UTC bleibt, weil die Termindaten selbst UTC-Mitternacht sind
    /// und die Seite sonst zwei Zeitzonen vergliche.
    public static string LaufenderMonat() => Schluessel(DateTime.UtcNow);
}
