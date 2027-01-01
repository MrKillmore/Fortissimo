namespace Fortissimo.Shared.Zeitplaene;

/// <summary>
/// Prüft, ob ein <see cref="Takt"/> eingetragen werden darf.
/// </summary>
public static class TaktPruefung
{
    /// <summary>Der späteste Tag des Monats, den es in jedem Monat gibt.</summary>
    public const int SpaetesterTagImMonat = 28;

    /// <summary>Die erlaubten Abstände in Stunden; es sind Teiler von 24, damit die Zeiten jeden Tag gleich liegen.</summary>
    public static readonly IReadOnlyList<int> ErlaubteStunden = [1, 2, 3, 4, 6, 8, 12];

    private const Wochentage AlleTage = (Wochentage)127;

    /// <summary>Prüft den Takt.</summary>
    /// <param name="takt">Der zu prüfende Takt.</param>
    /// <returns>Ein deutscher Satz zum ersten Fehler, oder <see langword="null"/>, wenn der Takt gültig ist.</returns>
    public static string? Fehler(Takt takt) => takt.Haeufigkeit switch
    {
        Haeufigkeit.TAEGLICH => null,
        Haeufigkeit.WOCHENTAGE => WochentageFehler(takt.Wochentage),
        Haeufigkeit.MONATLICH => takt.TagImMonat is >= 1 and <= SpaetesterTagImMonat
            ? null
            : $"Der Tag im Monat muss zwischen 1 und {SpaetesterTagImMonat} liegen.",
        Haeufigkeit.STUENDLICH => ErlaubteStunden.Contains(takt.IntervallStunden)
            ? null
            : $"Der Abstand muss {string.Join(", ", ErlaubteStunden)} Stunden betragen.",
        _ => "Unbekannte Häufigkeit.",
    };

    private static string? WochentageFehler(Wochentage auswahl)
    {
        if (auswahl == Wochentage.KEIN) return "Bitte mindestens einen Wochentag wählen.";
        return (auswahl & ~AlleTage) != 0 ? "Unbekannter Wochentag." : null;
    }
}
