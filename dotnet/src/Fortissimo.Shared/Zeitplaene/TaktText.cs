namespace Fortissimo.Shared.Zeitplaene;

/// <summary>
/// Gibt einen <see cref="Takt"/> als Satz in normaler Sprache wieder.
/// </summary>
public static class TaktText
{
    private const int LangeAufzaehlungAbStunden = 6;

    private static readonly (Wochentage Tag, string Adverb)[] Tage =
    [
        (Wochentage.MONTAG, "montags"), (Wochentage.DIENSTAG, "dienstags"), (Wochentage.MITTWOCH, "mittwochs"),
        (Wochentage.DONNERSTAG, "donnerstags"), (Wochentage.FREITAG, "freitags"), (Wochentage.SAMSTAG, "samstags"),
        (Wochentage.SONNTAG, "sonntags"),
    ];

    /// <summary>Beschreibt den Takt, etwa „Jeden Tag um 7:00 Uhr“.</summary>
    /// <param name="takt">Der zu beschreibende Takt.</param>
    /// <returns>Ein vollständiger Satz ohne Schlusspunkt.</returns>
    public static string Beschreibe(Takt takt) => takt.Haeufigkeit switch
    {
        Haeufigkeit.TAEGLICH => $"Jeden Tag um {Uhr(takt.Uhrzeit)} Uhr",
        Haeufigkeit.WOCHENTAGE => $"{Aufzaehlung(takt.Wochentage)} um {Uhr(takt.Uhrzeit)} Uhr",
        Haeufigkeit.MONATLICH => $"Am {takt.TagImMonat}. jedes Monats um {Uhr(takt.Uhrzeit)} Uhr",
        _ => Stunden(takt.IntervallStunden),
    };

    private static string Uhr(TimeOnly zeit) => $"{zeit.Hour}:{zeit.Minute:00}";

    private static string Aufzaehlung(Wochentage auswahl)
    {
        var namen = Tage.Where(t => auswahl.HasFlag(t.Tag)).Select(t => t.Adverb).ToList();
        if (namen.Count == 0) return "An keinem Wochentag";
        var satz = namen.Count == 1 ? namen[0] : $"{string.Join(", ", namen.Take(namen.Count - 1))} und {namen[^1]}";
        return char.ToUpperInvariant(satz[0]) + satz[1..];
    }

    private static string Stunden(int abstand)
    {
        if (abstand == 1) return "Jede Stunde";
        if (abstand < LangeAufzaehlungAbStunden) return $"Alle {abstand} Stunden, beginnend um 0:00 Uhr";
        var zeiten = Enumerable.Range(0, 24 / abstand).Select(i => $"{i * abstand}:00");
        return $"Alle {abstand} Stunden ({string.Join(", ", zeiten)} Uhr)";
    }
}
