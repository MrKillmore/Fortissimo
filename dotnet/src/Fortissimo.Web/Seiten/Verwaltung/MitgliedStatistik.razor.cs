using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class MitgliedStatistik
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter, EditorRequired] public int MitgliedId { get; set; }

    private MitgliedZusageStatistikDto? bilanz;
    private bool laeuft = true;
    private string? fehler;

    /// Keine Grundlage heisst Gedankenstrich, nicht "0 %" - "nie zugesagt" und "nichts,
    /// wozu man haette zusagen koennen" sind zweierlei.
    private static string Prozent(double? quote) =>
        quote is { } q ? $"{Math.Round(q * 100)} %" : "–";

    private static int Anteil(int teil, int ganzes) =>
        ganzes == 0 ? 0 : (int)Math.Round(teil * 100.0 / ganzes);

    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => bilanz = await Api.MitgliedStatistik(MitgliedId));
        laeuft = false;
    }
}
