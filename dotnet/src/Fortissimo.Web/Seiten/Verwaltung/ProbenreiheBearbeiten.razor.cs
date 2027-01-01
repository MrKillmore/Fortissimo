using Fortissimo.Shared.Probenreihen;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class ProbenreiheBearbeiten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    private ProbenreiheDto? reihe;
    private bool laeuft = true;
    private string? fehler;

    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        // Es gibt kein GET /probenreihen/{id} - die Liste holen und die eigene heraussuchen,
        // genau wie es die Einzelproben-Seite haelt.
        fehler = await Ladehelfer.Fehlermeldung(async () =>
            reihe = (await Api.Probenreihen()).FirstOrDefault(p => p.Id == Id));
        laeuft = false;
    }
}
