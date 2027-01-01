using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

/// Ein Punkt eines Verlaufs. Eigener Record statt `Balken`, weil die Beschriftung hier eine
/// Zeitangabe ist ("2019") und der Wert gemessen, nicht gezaehlt wird.
public sealed record Verlaufspunkt(string Label, int Wert);

public partial class Verlauf
{
    [Parameter, EditorRequired] public IReadOnlyList<Verlaufspunkt> Punkte { get; set; } = [];

    [Parameter] public int Hoehe { get; set; } = 130;

    /// Eine zusaetzliche CSS-Klasse fuer Linie, Flaeche und Punkt - damit lassen sich
    /// mehrere Verlaeufe auf einer Seite unterscheiden.
    [Parameter] public string Farbklasse { get; set; } = "";

    /// Die Zeichenbreite ist fest; `preserveAspectRatio="none"` streckt sie auf die Spalte.
    private const int Breite = 600;

    private static readonly double[] Hilfslinien = [0.25, 0.5, 0.75];

    private IReadOnlyList<(double X, double Y)> Koordinaten =>
        Diagrammrechnung.LinienPunkte([.. Punkte.Select(p => p.Wert)], Breite, Hoehe);

    /// Beide Koordinaten ueber `Diagrammrechnung.Zahl`: Das Komma trennt hier X von Y -
    /// ein deutsches Dezimalkomma machte aus einem Punkt zwei.
    private string Linie =>
        string.Join(' ', Koordinaten.Select(k => $"{Diagrammrechnung.Zahl(k.X)},{Diagrammrechnung.Zahl(k.Y)}"));

    /// Die Flaeche ist die Linie, unten herum geschlossen.
    private string Flaeche => $"0,{Hoehe} {Linie} {Breite},{Hoehe}";

    private (double X, double Y) Letzter => Koordinaten[^1];

    private string Beschreibung => string.Join(", ", Punkte.Select(p => $"{p.Label}: {p.Wert}"));
}
