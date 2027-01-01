namespace Fortissimo.Shared.Zeitplaene;

/// <summary>
/// Eine Auswahl von Wochentagen als Bitmaske; mehrere lassen sich kombinieren.
/// </summary>
[Flags]
public enum Wochentage
{
    /// <summary>Kein Wochentag gewählt.</summary>
    KEIN = 0,

    /// <summary>Montag.</summary>
    MONTAG = 1,

    /// <summary>Dienstag.</summary>
    DIENSTAG = 2,

    /// <summary>Mittwoch.</summary>
    MITTWOCH = 4,

    /// <summary>Donnerstag.</summary>
    DONNERSTAG = 8,

    /// <summary>Freitag.</summary>
    FREITAG = 16,

    /// <summary>Samstag.</summary>
    SAMSTAG = 32,

    /// <summary>Sonntag.</summary>
    SONNTAG = 64,
}
