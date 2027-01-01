using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class StammdatenWertBearbeiten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public string KategorieKey { get; set; } = "";
    [Parameter] public int Id { get; set; }

    private StammdatenWertDto? wert;
    private bool laeuft = true;
    private string? fehler;

    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        // Mit auchInaktive: Ein abgeschalteter Wert muss sich bearbeiten lassen, sonst
        // liesse er sich nie wieder einschalten.
        fehler = await Ladehelfer.Fehlermeldung(async () =>
            wert = (await Api.Stammdaten(KategorieKey, auchInaktive: true)).FirstOrDefault(w => w.Id == Id));
        laeuft = false;
    }
}
