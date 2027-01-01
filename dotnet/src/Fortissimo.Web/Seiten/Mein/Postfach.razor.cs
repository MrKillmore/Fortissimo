using Fortissimo.Shared.Mein;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Mein;

[Authorize]
public partial class Postfach
{
    // Voll qualifiziert: "Api" ist zugleich der Namensraum (Fortissimo.Web.Api) und die
    // Klasse darin - im Namensraum Fortissimo.Web.Seiten.Mein (ebenfalls unter
    // Fortissimo.Web) gewinnt der umschliessende Namensraum vor dem using, der bare
    // Typname waere CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    private List<MeineNachrichtDto> nachrichten = [];
    private bool laeuft = true;
    private string? fehler;

    protected override Task OnInitializedAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => nachrichten = await Api.MeineNachrichten());
        laeuft = false;
    }
}
