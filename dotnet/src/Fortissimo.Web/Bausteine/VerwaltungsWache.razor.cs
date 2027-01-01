using Fortissimo.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace Fortissimo.Web.Bausteine;

/// Wer keine Verwaltungs- oder Administratorrolle hat, sieht die Verwaltung nicht. Die API
/// antwortet ohnehin mit 403, aber die volle Seitenleiste mit lauter Fehlern zu zeigen
/// wirkt kaputt.
///
/// Drei Zustaende statt eines bool: Solange der Anmeldezustand nicht feststeht, wird
/// **nichts** gerendert. Ein vorschnelles Durchlassen zeigte einem Mitglied fuer einen
/// Wimpernschlag die Verwaltung, ein vorschnelles Blocken bricht die Seite fuer den
/// Berechtigten ab.
public partial class VerwaltungsWache
{
    private enum Wachstand { Unbekannt, Durchlassen, Verweigert }

    [Inject] private AuthenticationStateProvider Zustand { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private Wachstand stand = Wachstand.Unbekannt;

    protected override async Task OnInitializedAsync()
    {
        var benutzer = (await Zustand.GetAuthenticationStateAsync()).User;

        // Anonym wird durchgelassen, nicht umgeleitet: Um den Nichtangemeldeten kuemmert
        // sich [Authorize] auf der Seite, dessen NotAuthorized-Zweig (Routes.razor) eine
        // Umleitung auf /anmelden rendert - und der liegt im Rumpf dieses Layouts. Wer
        // hier blockte, naehme ihm die einzige Stelle, an der die Umleitung entsteht.
        if (benutzer.Identity?.IsAuthenticated != true)
        {
            stand = Wachstand.Durchlassen;
            return;
        }

        var darfVerwalten = benutzer.IsInRole(nameof(Role.ADMINISTRATOR)) || benutzer.IsInRole(nameof(Role.VERWALTUNG));
        stand = darfVerwalten ? Wachstand.Durchlassen : Wachstand.Verweigert;
        if (!darfVerwalten) Navigation.NavigateTo("/mein/termine", replace: true);
    }
}
