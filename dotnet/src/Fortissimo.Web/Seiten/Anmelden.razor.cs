using Fortissimo.Shared.Auth;
using Fortissimo.Web.Api;
using Fortissimo.Web.Auth;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten;

public partial class Anmelden
{
    // Voll qualifiziert: "Api" ist zugleich der Namensraum (Fortissimo.Web.Api) und die
    // Klasse darin - im Namensraum Fortissimo.Web.Seiten gewinnt der umschliessende
    // Namensraum vor dem using, der bare Typname waere CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private TokenSpeicher Tokens { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private readonly LoginDto formular = new();
    private string? fehler;
    private bool laeuft;

    private async Task Absenden()
    {
        fehler = null;
        laeuft = true;
        try
        {
            await Tokens.SetzeBeide(await Api.Anmelden(formular.Email, formular.Password));
            // Bewusst auf die Startseite: Dort sitzt die rollenabhaengige Weiche. Eine
            // zweite Weiche hier koennte auseinanderlaufen.
            Navigation.NavigateTo("/", replace: true);
        }
        catch (ApiFehler e)
        {
            fehler = e.StatusCode == 401 ? "E-Mail oder Passwort stimmt nicht." : e.Message;
        }
        finally
        {
            laeuft = false;
        }
    }
}
