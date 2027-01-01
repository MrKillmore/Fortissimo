using Fortissimo.Shared.Musikstuecke;

namespace Fortissimo.Web.Common;

/// Die beiden Blicke auf das Notenarchiv.
public enum Notenauswahl { Alle, Repertoire }

/// <summary>
/// Die Vorauswahl des Notenarchivs - Gegenstück zu <see cref="Mitgliederfilter"/>, nur
/// erheblich einfacher: Es gibt genau ein Merkmal, und es steht als `bool` am Stück.
///
/// Trotzdem eine eigene Klasse und keine zwei Zeilen in der Seite: Beschriftung,
/// Reihenfolge und Regel stehen damit an einer Stelle, und ein Test kann die Regel prüfen,
/// ohne die Seite zu rendern - dieselbe Aufteilung wie bei den Mitgliedern.
/// </summary>
public static class Notenfilter
{
    /// Die Reihenfolge der Schalter. „Alle Stücke" steht vorn und ist die Vorbelegung:
    /// Das ist der bisherige Zustand der Seite - wer sie öffnet, sieht weiterhin zuerst
    /// den ganzen Bestand und nicht eine stillschweigend eingeschränkte Menge.
    public static readonly IReadOnlyList<Notenauswahl> Reihenfolge =
        [Notenauswahl.Alle, Notenauswahl.Repertoire];

    public static string Beschriftung(Notenauswahl auswahl) => auswahl switch
    {
        Notenauswahl.Repertoire => "Im Repertoire",
        _ => "Alle Stücke",
    };

    public static IEnumerable<MusikstueckDto> Anwenden(
        IEnumerable<MusikstueckDto> stuecke, Notenauswahl auswahl) => auswahl switch
    {
        Notenauswahl.Repertoire => stuecke.Where(s => s.Repertoire),
        _ => stuecke,
    };
}
