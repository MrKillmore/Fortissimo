using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

public partial class Ring
{
    /// Derselbe `Balken`-Record wie bei der BalkenListe: Label und ganze Zahl - mehr
    /// braucht keines der sieben Statistik-Diagramme. Ein eigener Datenpunkttyp fuer den
    /// Ring waere ein zweiter Name fuer dieselbe Sache.
    [Parameter, EditorRequired] public IReadOnlyList<Balken> Daten { get; set; } = [];

    [Parameter] public int Groesse { get; set; } = 148;

    private int Summe => Daten.Sum(d => d.Anzahl);

    /// 14 px Rand, damit die 16 px breite Linie vollstaendig im Kasten liegt.
    private double Radius => Groesse / 2.0 - 14;

    private double Umfang => 2 * Math.PI * Radius;

    private IReadOnlyList<(double Laenge, double Versatz)> Segmente =>
        Diagrammrechnung.RingSegmente([.. Daten.Select(d => d.Anzahl)], Umfang);

    private IReadOnlyList<double> Prozente => Diagrammrechnung.Anteile([.. Daten.Select(d => d.Anzahl)]);

    private string Beschreibung =>
        string.Join(", ", Daten.Select((d, i) => $"{d.Label}: {Diagrammrechnung.Prozent(Prozente[i])} Prozent"));
}
