using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class StatistikProbenplanung
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    private ProbenplanungStatistikDto? daten;
    private bool laeuft = true;
    private string? fehler;

    private static int Stattgefunden(ProbenplanungStatistikDto d) => d.JeProbenreihe.Sum(p => p.Stattfindend);

    private static int Ausgefallen(ProbenplanungStatistikDto d) => d.JeProbenreihe.Sum(p => p.Ausgefallen);

    /// "N % aller Termine" - oder gar kein Hinweis, wenn es gar keine Termine gab. Ein
    /// "0 % aller Termine" bei null Proben waere eine Zahl ohne Bezug.
    ///
    /// Der Anteil wird auf `int` gerundet, bevor er in die Zeichenkette geht: Ein `double`
    /// ginge durch die Umgebungskultur, ein `int` kann das nicht (dieselbe Ueberlegung wie
    /// bei `Diagrammrechnung.Quote`). `AwayFromZero` wie ueberall im Projekt.
    private static string? Ausfallhinweis(ProbenplanungStatistikDto d)
    {
        var gesamt = Stattgefunden(d) + Ausgefallen(d);
        if (gesamt == 0) return null;
        var anteil = (int)Math.Round(Ausgefallen(d) * 100.0 / gesamt, MidpointRounding.AwayFromZero);
        return $"{anteil}% aller Termine";
    }

    private static IReadOnlyList<Balken> Stattgefundene(ProbenplanungStatistikDto d) =>
        [.. d.JeProbenreihe.Select(p => new Balken(p.Wert, p.Stattfindend))];

    private static IReadOnlyList<Balken> Ausfallquoten(ProbenplanungStatistikDto d) =>
        [.. d.JeProbenreihe.Select(p => new Balken(
            $"{p.Wert} · {p.Ausgefallen} von {p.Stattfindend + p.Ausgefallen}",
            Diagrammrechnung.Prozentpunkte(p.Ausfallquote)))];

    /// Nur, wer ueberhaupt eine stattgefundene Probe hatte - dieselbe Ueberlegung wie bei
    /// der Zusagequote: "0 von 0" ist keine Anwesenheitsquote.
    private static IReadOnlyList<Balken> Anwesenheit(ProbenplanungStatistikDto d) =>
        [.. d.AnwesenheitsquoteJeMitglied.Where(m => m.Stattfindend > 0)
            .Select(m => new Balken($"{m.Name} · {m.ProbenreiheWert} · {m.Anwesend} von {m.Stattfindend}",
                Diagrammrechnung.Prozentpunkte(m.Quote)))];

    /// **`JahresAnwesendEintrag` heisst sein Zaehlfeld `AnzahlAnwesend`, nicht `Anzahl`** -
    /// anders als `JahresAnzahlEintrag`, mit dem es sonst zeichengleich waere. Balken und
    /// Label vertauscht faellt nicht auf, weil beides vierstellig sein kann.
    private static IReadOnlyList<Balken> JeJahr(AusbilderVerguetungEintrag a) =>
        [.. a.JeJahr.Select(j => new Balken(j.Jahr.ToString(), j.AnzahlAnwesend))];

    protected override async Task OnInitializedAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => daten = await Api.StatistikProbenplanung());
        laeuft = false;
    }
}
