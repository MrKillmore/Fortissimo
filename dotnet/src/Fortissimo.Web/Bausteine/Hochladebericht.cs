namespace Fortissimo.Web.Bausteine;

/// <summary>
/// Sammelt, was beim Hochladen mehrerer Dateien gelungen und was gescheitert ist, und formuliert daraus die
/// Meldung am Ende des Durchgangs.
/// </summary>
/// <param name="gesamt">Die Zahl der Dateien, die hochgeladen werden sollten.</param>
public sealed class Hochladebericht(int gesamt)
{
    private readonly List<(string Dateiname, string Grund)> gescheitert = [];

    /// <summary>Die Zahl der Dateien, die hochgeladen werden konnten.</summary>
    public int GelungenAnzahl { get; private set; }

    /// <summary>Ob alle Dateien hochgeladen werden konnten.</summary>
    public bool AllesGelungen => gesamt > 0 && gescheitert.Count == 0;

    /// <summary>Ob keine einzige Datei hochgeladen werden konnte.</summary>
    public bool NichtsGelungen => GelungenAnzahl == 0;

    /// <summary>Die Meldung, die am Ende des Durchgangs gezeigt wird.</summary>
    public string Text
    {
        get
        {
            if (AllesGelungen) return gesamt == 1 ? "Datei hochgeladen." : $"{GelungenAnzahl} Dateien hochgeladen.";
            var nicht = string.Join("; ", gescheitert.Select(g => $"{g.Dateiname} ({g.Grund})"));
            return $"{GelungenAnzahl} von {gesamt} Dateien hochgeladen. Nicht hochgeladen: {nicht}.";
        }
    }

    /// <summary>Vermerkt, dass eine Datei hochgeladen werden konnte.</summary>
    public void Gelungen() => GelungenAnzahl++;

    /// <summary>Vermerkt, dass eine Datei nicht hochgeladen werden konnte.</summary>
    /// <param name="dateiname">Der Name der Datei.</param>
    /// <param name="grund">Der Grund, in einem Satzteil.</param>
    public void Gescheitert(string dateiname, string grund) => gescheitert.Add((dateiname, grund));
}
