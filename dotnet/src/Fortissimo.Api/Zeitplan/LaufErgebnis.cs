namespace Fortissimo.Api.Zeitplan;

/// <summary>
/// Das Ergebnis eines einzelnen Laufs einer <see cref="IZeitplanAufgabe"/>.
/// </summary>
/// <param name="Erfolg">Ob der Lauf gelang.</param>
/// <param name="Meldung">Ein Satz zum Ergebnis, den die Verwaltung in der Jobliste sieht.</param>
public sealed record LaufErgebnis(bool Erfolg, string Meldung)
{
    /// <summary>Erzeugt das Ergebnis eines gelungenen Laufs.</summary>
    /// <param name="meldung">Ein Satz zum Ergebnis.</param>
    /// <returns>Das Ergebnis.</returns>
    public static LaufErgebnis Ok(string meldung) => new(true, meldung);

    /// <summary>Erzeugt das Ergebnis eines gescheiterten Laufs.</summary>
    /// <param name="meldung">Ein Satz dazu, was schiefging.</param>
    /// <returns>Das Ergebnis.</returns>
    public static LaufErgebnis Fehler(string meldung) => new(false, meldung);
}
