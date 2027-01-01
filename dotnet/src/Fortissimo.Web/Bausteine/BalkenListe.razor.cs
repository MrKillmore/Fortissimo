using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

/// Ein Datenpunkt der Balkenliste.
public sealed record Balken(string Label, int Anzahl, string? Ziel = null);

public partial class BalkenListe
{
    [Parameter, EditorRequired] public IReadOnlyList<Balken> Daten { get; set; } = [];

    /// Wird hinter die Zahl gehaengt, etwa " €". Leer heisst: nur die Zahl.
    [Parameter] public string Einheit { get; set; } = "";

    /// Eine zusaetzliche CSS-Klasse fuer die Fuellung. Sie unterscheidet zwei Reihen, die
    /// nebeneinander stehen und Gegenteiliges zeigen - Eintritte gegen Austritte,
    /// Zusagequote gegen Nicht-erschienen-Quote, stattgefundene Proben gegen Ausfallquote;
    /// ohne den Parameter saehen beide gleich aus.
    ///
    /// Die Zahl steht weiterhin im Klartext neben jedem Balken - die Farbe ist die
    /// Verstaerkung, nicht die Aussage.
    [Parameter] public string Farbklasse { get; set; } = "";

    /// Je Liste eigens skaliert, nicht gegen ein globales Maximum - sonst waeren zwei
    /// Diagramme nebeneinander nicht vergleichbar, weil beide gegen dieselbe fremde Zahl
    /// laufen (siehe CLAUDE.md: "axis scaling per-series, not against the global maximum").
    private int Groesster => Daten.Count == 0 ? 0 : Daten.Max(d => d.Anzahl);

    /// Ganzzahlig in Prozent; `Groesster == 0` ergibt 0 statt einer Division durch null.
    ///
    /// `AwayFromZero` wie in `Diagrammrechnung.Anteile`/`Prozentpunkte`: .NET rundet den
    /// Mittelpunkt von Haus aus zur geraden Zahl (1 von 8 sind 12,5 % - ohne den Zusatz 12,
    /// mit ihm 13).
    private int Anteil(Balken punkt) =>
        Groesster == 0
            ? 0
            : (int)Math.Round(punkt.Anzahl * 100.0 / Groesster, MidpointRounding.AwayFromZero);
}
