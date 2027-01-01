using Fortissimo.Web.Auth;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

public partial class PasswortWache
{
    [Inject] private FortissimoAuthStateProvider Zustand { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    protected override void OnParametersSet()
    {
        if (Zustand.Nutzlast is { MussPasswortAendern: true } && !AufDerPasswortSeite)
            Navigation.NavigateTo("/passwort-aendern", replace: true);
    }

    /// `ToBaseRelativePath` statt `Navigation.Uri.EndsWith`: Letzteres bricht bei einem
    /// angehaengten Fragezeichen oder abschliessenden Schraegstrich ("/passwort-aendern?x=1",
    /// "/passwort-aendern/") und liesse die Wache dann ins Leere laufen. Anfrage- und
    /// Verweisteil werden deshalb abgeschnitten, bevor verglichen wird.
    private bool AufDerPasswortSeite =>
        Navigation.ToBaseRelativePath(Navigation.Uri).Split('?', '#')[0].TrimEnd('/') == "passwort-aendern";
}
