using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

public partial class Torte
{
    /// Derselbe `Balken`-Record wie bei Ring und BalkenListe - Label und ganze Zahl.
    [Parameter, EditorRequired] public IReadOnlyList<Balken> Daten { get; set; } = [];

    [Parameter] public int Groesse { get; set; } = 220;

    /// Kategorien mit 0 fallen HERAUS, anders als beim Ring: Ein Sektor der Groesse null
    /// waere ein unsichtbarer Pfad mit einem sichtbaren Legendeneintrag - die Legende
    /// behauptete eine Farbe, die nirgends vorkommt.
    ///
    /// Einmal je Rendervorgang berechnet und gemerkt: `Sektor(i)` und die Legende greifen
    /// beide auf die gefilterte Liste zu - als Ausdruckseigenschaft waere das Filtern
    /// quadratisch in der Kategorienzahl.
    private IReadOnlyList<Balken> Gefuellt { get; set; } = [];

    private IReadOnlyList<double> Prozente { get; set; } = [];

    private int Summe => Gefuellt.Sum(d => d.Anzahl);

    private double Mitte => Groesse / 2.0;

    /// 2 px Rand, damit der 1,5 px breite Trennstrich der Segmente nicht abgeschnitten wird.
    private double Radius => Groesse / 2.0 - 2;

    private string Beschreibung => string.Join(", ", Gefuellt.Select((d, i) =>
        $"{d.Label}: {d.Anzahl} ({Diagrammrechnung.Prozent(Prozente[i])} Prozent)"));

    /// `Daten` kann sich zwischen zwei Rendervorgaengen aendern - deshalb hier und nicht in
    /// OnInitialized.
    protected override void OnParametersSet()
    {
        Gefuellt = [.. Daten.Where(d => d.Anzahl > 0)];
        Prozente = Diagrammrechnung.Anteile([.. Gefuellt.Select(d => d.Anzahl)]);
    }

    /// Der Pfad eines Kreissektors, beginnend oben, im Uhrzeigersinn.
    ///
    /// `large-arc-flag` (die 1 hinter den beiden Radien) muss gesetzt sein, sobald der
    /// Sektor mehr als einen Halbkreis einnimmt - sonst zeichnet SVG den KURZEN Bogen, und
    /// aus 70 % wuerden optisch 30 %.
    private string Sektor(int i)
    {
        var start = -Math.PI / 2 + Gefuellt.Take(i).Sum(d => d.Anzahl) / (double)Summe * 2 * Math.PI;
        var ende = start + Gefuellt[i].Anzahl / (double)Summe * 2 * Math.PI;
        var gross = ende - start > Math.PI ? 1 : 0;
        return $"M {Diagrammrechnung.Zahl(Mitte)} {Diagrammrechnung.Zahl(Mitte)} "
            + $"L {Punkt(start)} A {Diagrammrechnung.Zahl(Radius)} {Diagrammrechnung.Zahl(Radius)} "
            + $"0 {gross} 1 {Punkt(ende)} Z";
    }

    private string Punkt(double winkel) =>
        $"{Diagrammrechnung.Zahl(Mitte + Radius * Math.Cos(winkel))} "
        + $"{Diagrammrechnung.Zahl(Mitte + Radius * Math.Sin(winkel))}";
}
