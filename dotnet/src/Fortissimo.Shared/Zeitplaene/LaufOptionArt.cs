namespace Fortissimo.Shared.Zeitplaene;

/// <summary>
/// Beschreibt, wie sich eine <see cref="LaufOption"/> einstellen lässt.
/// </summary>
public enum LaufOptionArt
{
    /// <summary>Eine ganze Zahl zwischen Minimum und Maximum.</summary>
    ZAHL,

    /// <summary>Ein Schalter; gespeichert als 0 (aus) oder 1 (an).</summary>
    SCHALTER,
}
