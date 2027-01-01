namespace Fortissimo.Shared.Zeitplaene;

/// <summary>
/// Beschreibt, wann und wie oft ein zeitgesteuerter Lauf ausgeführt wird, ohne dass jemand
/// einen Cron-Ausdruck kennen muss. Alle Zeiten gelten in Europe/Berlin.
/// </summary>
/// <param name="Haeufigkeit">Die Art der Wiederkehr.</param>
/// <param name="Uhrzeit">Die Uhrzeit des Laufs; bei <see cref="Haeufigkeit.STUENDLICH"/> ohne Bedeutung.</param>
/// <param name="Wochentage">Die gewählten Wochentage; nur bei <see cref="Haeufigkeit.WOCHENTAGE"/> von Bedeutung.</param>
/// <param name="TagImMonat">Der Tag des Monats (1 bis 28); nur bei <see cref="Haeufigkeit.MONATLICH"/> von Bedeutung.</param>
/// <param name="IntervallStunden">Der Abstand in Stunden; nur bei <see cref="Haeufigkeit.STUENDLICH"/> von Bedeutung.</param>
/// <remarks>
/// Gespeichert werden diese Angaben und nicht der Cron-Ausdruck: Sie lassen sich in
/// Auswahlfeldern eingeben, prüfen und in einem Satz wiedergeben. Der Cron-Ausdruck entsteht
/// erst in <see cref="ZuCron"/>, für die Berechnung des nächsten Laufs.
/// </remarks>
public sealed record Takt(Haeufigkeit Haeufigkeit, TimeOnly Uhrzeit, Wochentage Wochentage, int TagImMonat, int IntervallStunden)
{
    /// <summary>Erzeugt einen Takt, der jeden Tag läuft.</summary>
    /// <param name="uhrzeit">Die Uhrzeit des Laufs.</param>
    /// <returns>Der neue Takt.</returns>
    public static Takt Taeglich(TimeOnly uhrzeit) => new(Haeufigkeit.TAEGLICH, uhrzeit, Wochentage.KEIN, 1, 1);

    /// <summary>Erzeugt einen Takt, der an bestimmten Wochentagen läuft.</summary>
    /// <param name="wochentage">Die gewählten Wochentage.</param>
    /// <param name="uhrzeit">Die Uhrzeit des Laufs.</param>
    /// <returns>Der neue Takt.</returns>
    public static Takt AnWochentagen(Wochentage wochentage, TimeOnly uhrzeit) => new(Haeufigkeit.WOCHENTAGE, uhrzeit, wochentage, 1, 1);

    /// <summary>Erzeugt einen Takt, der an einem festen Tag des Monats läuft.</summary>
    /// <param name="tag">Der Tag des Monats (1 bis 28).</param>
    /// <param name="uhrzeit">Die Uhrzeit des Laufs.</param>
    /// <returns>Der neue Takt.</returns>
    public static Takt Monatlich(int tag, TimeOnly uhrzeit) => new(Haeufigkeit.MONATLICH, uhrzeit, Wochentage.KEIN, tag, 1);

    /// <summary>Erzeugt einen Takt, der alle paar Stunden läuft, ab Mitternacht gezählt.</summary>
    /// <param name="stunden">Der Abstand in Stunden.</param>
    /// <returns>Der neue Takt.</returns>
    public static Takt AlleStunden(int stunden) => new(Haeufigkeit.STUENDLICH, TimeOnly.MinValue, Wochentage.KEIN, 1, stunden);

    /// <summary>
    /// Übersetzt den Takt in einen Cron-Ausdruck mit fünf Feldern (Minute, Stunde, Tag, Monat, Wochentag).
    /// </summary>
    /// <returns>Der Cron-Ausdruck; er ist nur für gültige Takte aussagekräftig, siehe <see cref="TaktPruefung"/>.</returns>
    public string ZuCron() => Haeufigkeit switch
    {
        Haeufigkeit.TAEGLICH => $"{Uhrzeit.Minute} {Uhrzeit.Hour} * * *",
        Haeufigkeit.WOCHENTAGE => $"{Uhrzeit.Minute} {Uhrzeit.Hour} * * {CronWochentage()}",
        Haeufigkeit.MONATLICH => $"{Uhrzeit.Minute} {Uhrzeit.Hour} {TagImMonat} * *",
        _ => $"0 */{IntervallStunden} * * *",
    };

    /// <summary>
    /// Setzt die Angaben zurück, die für die gewählte Häufigkeit ohne Bedeutung sind.
    /// </summary>
    /// <returns>Derselbe Takt in der Form, die die Fabrikmethoden erzeugen; zwei gleichwirkende Takte sind danach gleich.</returns>
    public Takt Normalisiert() => Haeufigkeit switch
    {
        Haeufigkeit.TAEGLICH => Taeglich(Uhrzeit),
        Haeufigkeit.WOCHENTAGE => AnWochentagen(Wochentage, Uhrzeit),
        Haeufigkeit.MONATLICH => Monatlich(TagImMonat, Uhrzeit),
        _ => AlleStunden(IntervallStunden),
    };

    private string CronWochentage()
    {
        // Cron zählt Sonntag als 0; die Reihenfolge Montag bis Samstag, dann Sonntag, hält die Ausgabe lesbar.
        (Wochentage Tag, int Zahl)[] zuordnung =
        [
            (Wochentage.MONTAG, 1), (Wochentage.DIENSTAG, 2), (Wochentage.MITTWOCH, 3), (Wochentage.DONNERSTAG, 4),
            (Wochentage.FREITAG, 5), (Wochentage.SAMSTAG, 6), (Wochentage.SONNTAG, 0),
        ];
        return string.Join(',', zuordnung.Where(z => Wochentage.HasFlag(z.Tag)).Select(z => z.Zahl));
    }
}
