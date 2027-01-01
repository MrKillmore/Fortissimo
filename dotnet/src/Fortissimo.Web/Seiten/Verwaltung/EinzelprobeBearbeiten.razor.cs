using Fortissimo.Shared.Einzelproben;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class EinzelprobeBearbeiten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    private EinzelprobeDto? probe;
    private bool laeuft = true;
    private string? fehler;

    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => probe = await Api.Einzelprobe(Id));
        laeuft = false;
    }
}
