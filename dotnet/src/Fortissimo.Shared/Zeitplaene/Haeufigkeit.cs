namespace Fortissimo.Shared.Zeitplaene;

/// <summary>
/// Beschreibt, in welcher Art ein zeitgesteuerter Lauf wiederkehrt.
/// </summary>
public enum Haeufigkeit
{
    /// <summary>Jeden Tag zur selben Uhrzeit.</summary>
    TAEGLICH,

    /// <summary>An ausgewählten Wochentagen zur selben Uhrzeit.</summary>
    WOCHENTAGE,

    /// <summary>An einem festen Tag des Monats zur selben Uhrzeit.</summary>
    MONATLICH,

    /// <summary>In regelmäßigem Abstand von einigen Stunden, ab Mitternacht gezählt.</summary>
    STUENDLICH,
}
