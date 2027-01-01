using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class TerminartNeu
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    private List<InstrumententypDto> instrumententypen = [];
    private List<StammdatenWertDto> vortragsarten = [];
    private bool laeuft = true;
    private string? fehler;

    protected override async Task OnInitializedAsync()
    {
        // Beide Nachschlagelisten fuellen ein FORMULAR - kein `Notfalls`: Ein Ausfall
        // gehoert gemeldet, sonst stuenden hier leere Klapplisten ohne Erklaerung.
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            var typenAufgabe = Api.Instrumententypen();
            var vortragsartenAufgabe = Api.Stammdaten("vortragsarten");
            await Task.WhenAll(typenAufgabe, vortragsartenAufgabe);
            instrumententypen = await typenAufgabe;
            vortragsarten = await vortragsartenAufgabe;
        });
        laeuft = false;
    }
}
