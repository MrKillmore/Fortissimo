using Fortissimo.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace Fortissimo.Web.Layout;

/// Waehlt fuer die Kontoseiten die Schale nach Rolle: Wer verwalten darf, bekommt die
/// Seitenleiste der Verwaltung, alle anderen die untere Reiterleiste des
/// Mitgliederbereichs. Genau das tut die TypeScript-Vorlage in der Route-Group (konto).
public partial class KontoLayout
{
    [Inject] private AuthenticationStateProvider Zustand { get; set; } = null!;

    private bool darfVerwalten;

    /// Bis die Rolle feststeht, wird GAR NICHTS gerendert - nicht ersatzweise die
    /// Mitgliederschale. Sonst blitzte bei jedem Aufruf durch einen Verwalter fuer einen
    /// Wimpernschlag die falsche Navigation auf, und zwar die mit der Reiterleiste am
    /// unteren Rand: ein sichtbarer Sprung des ganzen Seitenaufbaus.
    ///
    /// Anders als bei `VerwaltungNavigation` (dort blenden die Admin-Punkte lieber kurz aus)
    /// geht es hier nicht um einzelne Eintraege, sondern um die Schale selbst.
    private bool geklaert;

    protected override async Task OnInitializedAsync()
    {
        var benutzer = (await Zustand.GetAuthenticationStateAsync()).User;
        darfVerwalten = benutzer.IsInRole(nameof(Role.ADMINISTRATOR)) || benutzer.IsInRole(nameof(Role.VERWALTUNG));
        geklaert = true;
    }
}
