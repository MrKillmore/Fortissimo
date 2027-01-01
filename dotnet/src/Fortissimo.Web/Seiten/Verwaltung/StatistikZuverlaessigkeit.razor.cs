using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class StatistikZuverlaessigkeit
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    private ZuverlaessigkeitStatistikDto? daten;
    private bool laeuft = true;
    private string? fehler;

    /// "8 von 12". **`MitgliedQuoteEintrag` ist KEIN `QuoteEintrag`** und erbt nicht davon -
    /// zwei unabhaengige Records mit gleichen Feldnamen. Daher zwei Ueberladungen, damit die
    /// Aufrufstelle an beiden Stellen gleich aussieht.
    private static string Bezug(QuoteEintrag e) => $"{e.Zaehler} von {e.Nenner}";

    private static string Bezug(MitgliedQuoteEintrag e) => $"{e.Zaehler} von {e.Nenner}";

    /// Nur wer ueberhaupt gefragt wurde, taucht auf - sonst stuende jemand mit "0 von 0"
    /// als unzuverlaessig da, obwohl er nie eingeladen wurde.
    private static IReadOnlyList<Balken> Zusagen(ZuverlaessigkeitStatistikDto d) =>
        [.. d.ZusageQuoteJeMitglied.Where(m => m.Nenner > 0)
            .Select(m => new Balken($"{m.Name} · {Bezug(m)}", Diagrammrechnung.Prozentpunkte(m.Quote),
                Detailziel(m, ZusagenDetailArt.Zusagen)))];

    /// Hier ist die Bedingung eine ANDERE: `Zaehler > 0`. Wer zugesagt und nie gefehlt hat,
    /// gehoert nicht in eine Liste "Zugesagt, aber nicht erschienen" - auch nicht mit 0 %.
    private static IReadOnlyList<Balken> NichtErschienen(ZuverlaessigkeitStatistikDto d) =>
        [.. d.NoShowQuoteJeMitglied.Where(m => m.Zaehler > 0)
            .Select(m => new Balken($"{m.Name} · {Bezug(m)}", Diagrammrechnung.Prozentpunkte(m.Quote),
                Detailziel(m, ZusagenDetailArt.Fehlt)))];

    /// <summary>Returns the address of the detail page behind a figure.</summary>
    /// <param name="m">The member entry.</param>
    /// <param name="art">Which invitations are listed.</param>
    /// <returns>The relative address.</returns>
    private static string Detailziel(MitgliedQuoteEintrag m, ZusagenDetailArt art) =>
        $"/statistik/zuverlaessigkeit/{m.MitgliedId}?art={art}";

    protected override async Task OnInitializedAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => daten = await Api.StatistikZuverlaessigkeit());
        laeuft = false;
    }
}
