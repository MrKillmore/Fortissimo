using Fortissimo.Shared.Musikstuecke;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class MusikstueckBearbeiten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    private MusikstueckDto? stueck;
    private bool laeuft = true;
    private string? fehler;

    private async Task<IReadOnlyList<int>> AlleKennungen() => [.. (await Api.Musikstuecke()).Select(m => m.Id)];

    /// OnParametersSetAsync, nicht OnInitializedAsync: Ein Klick auf "nächster Eintrag"
    /// wechselt nur den Routenparameter, die Komponente bleibt dieselbe.
    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => stueck = await Api.Musikstueck(Id));
        laeuft = false;
    }
}
