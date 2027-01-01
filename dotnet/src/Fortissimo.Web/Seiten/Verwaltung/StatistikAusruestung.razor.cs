using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class StatistikAusruestung
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    private AusruestungsStatistikDto? daten;
    private bool laeuft = true;
    private string? fehler;

    /// **`AusruestungsTypWert` heisst sein Textfeld `Typ`, NICHT `Label`** - anders als
    /// `VerteilungsEintrag` und `TerminartUmsatzEintrag`. Deshalb geht diese Liste nicht
    /// ueber `Diagrammrechnung.Aus`.
    private static IReadOnlyList<Balken> JeTyp(AusruestungsStatistikDto d) =>
        [.. d.JeTyp.Select(t => new Balken(t.Typ, t.Anzahl))];

    /// Der Balken traegt den Centwert, das Label den Eurobetrag: Die Balkenlaenge ist ein
    /// Verhaeltnis, und ein Verhaeltnis aus Cent ist dasselbe wie eines aus Euro; der
    /// lesbare Betrag gehoert in den Text.
    private static IReadOnlyList<Balken> WertJeTyp(AusruestungsStatistikDto d) =>
        [.. d.JeTyp.Select(t => new Balken($"{t.Typ} · {Anzeige.Euro(t.AnschaffungswertCent)}",
            t.AnschaffungswertCent))];

    /// Ausgemustert steht mit, obwohl es kein Ort ist: Die drei Zahlen ergeben zusammen
    /// den Gesamtbestand, und ohne die dritte fehlte im Ring der Rest.
    private static IReadOnlyList<Balken> Verbleib(AusruestungsStatistikDto d) =>
    [
        new("Ausgegeben", d.Ausgegeben),
        new("Im Lager", d.ImLager),
        new("Ausgemustert", d.Ausgemustert),
    ];

    protected override async Task OnInitializedAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => daten = await Api.StatistikAusruestung());
        laeuft = false;
    }
}
