using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class InstrumententypBearbeiten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    private InstrumententypDto? typ;
    private List<StammdatenWertDto> vortragsarten = [];
    private bool laeuft = true;
    private string? fehler;

    /// `OnParametersSetAsync`, nicht `OnInitializedAsync`: Ein Wechsel der Id beim Blaettern
    /// haelt denselben Komponentenbaum - ohne dies bliebe der alte Datensatz stehen.
    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            // Es gibt kein GET /instrumententypen/{id} - die Liste holen und den eigenen
            // heraussuchen, wie es die Einzelproben-Seite mit ihrer Reihe hält.
            var alle = await Api.Instrumententypen();
            typ = alle.FirstOrDefault(t => t.Id == Id);
            vortragsarten = await Api.Stammdaten("vortragsarten");
        });
        laeuft = false;
    }
}
