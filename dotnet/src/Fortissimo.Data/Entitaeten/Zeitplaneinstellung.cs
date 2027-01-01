using Fortissimo.Shared.Zeitplaene;

namespace Fortissimo.Data.Entitaeten;

/// <summary>
/// Hält fest, was die Verwaltung an einem zeitgesteuerten Lauf geändert hat, und wie der letzte Lauf endete.
/// </summary>
/// <remarks>
/// Eine Zeile gibt es erst, wenn jemand etwas ändert oder ein Lauf stattgefunden hat. Gesetzt sind nur
/// Überschreibungen: <see langword="null"/> heißt „es gilt die Vorgabe aus dem Code“. So wirkt eine später
/// geänderte Vorgabe weiter, solange niemand sie überschrieben hat.
/// </remarks>
public partial class Zeitplaneinstellung
{
    /// <summary>Gets or sets die stabile Kennung des Laufs (<c>IZeitplanAufgabe.Schluessel</c>).</summary>
    public string Schluessel { get; set; } = null!;

    /// <summary>Gets or sets die Überschreibung des Schalters, oder <see langword="null"/> für die Vorgabe.</summary>
    public bool? Aktiv { get; set; }

    /// <summary>Gets or sets die Überschreibung der Häufigkeit, oder <see langword="null"/>, wenn der Takt der Vorgabe gilt.</summary>
    public Haeufigkeit? Haeufigkeit { get; set; }

    /// <summary>Gets or sets die Uhrzeit des überschriebenen Takts.</summary>
    public TimeOnly? Uhrzeit { get; set; }

    /// <summary>Gets or sets die Wochentage des überschriebenen Takts.</summary>
    public Wochentage? Wochentage { get; set; }

    /// <summary>Gets or sets den Tag im Monat des überschriebenen Takts.</summary>
    public int? TagImMonat { get; set; }

    /// <summary>Gets or sets den Stundenabstand des überschriebenen Takts.</summary>
    public int? IntervallStunden { get; set; }

    /// <summary>Gets or sets den Zeitpunkt des letzten Laufs in UTC.</summary>
    public DateTime? LetzterLauf { get; set; }

    /// <summary>Gets or sets a value indicating whether der letzte Lauf gelang.</summary>
    public bool? LetzterLaufErfolgreich { get; set; }

    /// <summary>Gets or sets die Meldung des letzten Laufs.</summary>
    public string? LetzteMeldung { get; set; }
}
