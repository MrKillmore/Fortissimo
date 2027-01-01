using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class TerminartBearbeiten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    private TerminartDto? art;
    private List<InstrumententypDto> instrumententypen = [];
    private List<StammdatenWertDto> vortragsarten = [];
    private bool laeuft = true;
    private string? fehler;

    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            // Kein GET /terminarten/{id} - die Liste holen und die eigene heraussuchen.
            art = (await Api.Terminarten()).FirstOrDefault(a => a.Id == Id);
            instrumententypen = await Api.Instrumententypen();
            // `auchInaktive`, damit eine bereits gesetzte, inzwischen abgeschaltete
            // Vortragsart im Feld stehen bleibt und beim Speichern nicht stillschweigend
            // verloren geht.
            vortragsarten = await Api.Stammdaten("vortragsarten", auchInaktive: true);
        });
        laeuft = false;
    }
}
