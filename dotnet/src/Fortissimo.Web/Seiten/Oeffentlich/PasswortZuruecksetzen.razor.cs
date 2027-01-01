using System.ComponentModel.DataAnnotations;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Oeffentlich;

/// Eigenes Formularmodell statt `PasswortZuruecksetzenDto`: Das Wiederholungsfeld ist
/// Eingabepruefung dieser Seite, kein Teil des Vertrags mit dem Server, und der Token steht
/// in der Adresse, nicht im Formular.
public sealed class PasswortZuruecksetzenFormular
{
    [Required(ErrorMessage = "Neues Passwort ist erforderlich")]
    [MinLength(Passwortregeln.Mindestlaenge, ErrorMessage = "Neues Passwort muss mindestens zwölf Zeichen lang sein")]
    public string NeuesPasswort { get; set; } = "";

    [Required(ErrorMessage = "Bitte das neue Passwort wiederholen")]
    [Compare(nameof(NeuesPasswort), ErrorMessage = "Die Passwörter stimmen nicht überein")]
    public string WiederholtesPasswort { get; set; } = "";
}

public partial class PasswortZuruecksetzen
{
    // Voll qualifiziert: siehe Anmelden.razor.cs (CS0118).
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    /// Der Token aus dem Link der Mail: `/passwort-zuruecksetzen?token=…`.
    [SupplyParameterFromQuery(Name = "token")]
    public string? Token { get; set; }

    private readonly PasswortZuruecksetzenFormular formular = new();
    private string? fehler;
    private bool laeuft;

    private async Task Absenden()
    {
        fehler = null;
        laeuft = true;
        try
        {
            await Api.PasswortZuruecksetzen(Token!, formular.NeuesPasswort);
            // Kein Anmelden im Hintergrund: Das neue Passwort soll einmal von Hand
            // eingegeben werden, und ein Token fuer die neue Sitzung gibt es hier ohnehin
            // nicht (der Endpunkt antwortet mit 204).
            Navigation.NavigateTo("/anmelden", replace: true);
            Rueckmeldung.Erfolg("Passwort gesetzt — bitte melde dich neu an.");
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
        }
        catch (Exception)
        {
            fehler = "Das Passwort konnte nicht gesetzt werden. Der Link ist ungültig oder abgelaufen.";
        }
        finally
        {
            laeuft = false;
        }
    }
}
