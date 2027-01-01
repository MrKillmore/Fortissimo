using System.Text.RegularExpressions;

namespace Fortissimo.Api.Common;

/// <summary>
/// Dateiname fuer ein Kundendokument.
///
/// Spielauftrag und Rechnung liegen als gewoehnliche Dateianhaenge in der Kundenakte -
/// zwischen Vertraegen, Schriftwechsel und Fotos. Ein Name wie "rechnung-9.pdf" sagt dort
/// nichts; wer die Akte oeffnet, will Anlass und Datum lesen, ohne das PDF anzuklicken.
/// </summary>
public static partial class Dokumentname
{
    /// <c>datum</c> steht als UTC-Mitternacht in der DB (ZeitstempelKonvention); die
    /// Kalenderfelder werden unveraendert uebernommen, ohne Zeitzonenumrechnung.
    public static string DokumentDateiname(string art, int nummer, string bezeichnung, DateTime datum) =>
        $"{art} {nummer} - {datum:yyyy-MM-dd} - {Saeubere(bezeichnung)}.pdf";

    [GeneratedRegex("""[\\/:*?"<>|]""")]
    private static partial Regex PfadtrennerMuster();

    [GeneratedRegex(@"\s+")]
    private static partial Regex LeerraumMuster();

    /// Was in Dateinamen nichts zu suchen hat - Pfadtrenner allen voran.
    private static string Saeubere(string text) =>
        LeerraumMuster().Replace(PfadtrennerMuster().Replace(text, " "), " ").Trim();
}
