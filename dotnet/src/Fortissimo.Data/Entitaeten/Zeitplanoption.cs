namespace Fortissimo.Data.Entitaeten;

/// <summary>
/// Hält fest, welchen Wert die Verwaltung für eine Einstellung eines zeitgesteuerten Laufs gewählt hat.
/// </summary>
/// <remarks>
/// Eine Zeile gibt es nur für Werte, die von der Vorgabe des Laufs abweichen; fehlt sie, gilt die Vorgabe aus dem Code.
/// Ein Schalter steht als 0 (aus) oder 1 (an).
/// </remarks>
public partial class Zeitplanoption
{
    /// <summary>Gets or sets die stabile Kennung des Laufs (<c>IZeitplanAufgabe.Schluessel</c>).</summary>
    public string Lauf { get; set; } = null!;

    /// <summary>Gets or sets die stabile Kennung der Einstellung innerhalb des Laufs.</summary>
    public string Option { get; set; } = null!;

    /// <summary>Gets or sets den gewählten Wert.</summary>
    public int Wert { get; set; }
}
