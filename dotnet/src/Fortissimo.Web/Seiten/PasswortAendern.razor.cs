using System.ComponentModel.DataAnnotations;
using Fortissimo.Web.Api;
using Fortissimo.Web.Auth;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten;

/// Eigenes Formularmodell statt des gemeinsamen `PasswortAendernDto` (Fortissimo.Shared):
/// Das Wiederholungsfeld ist reine Eingabepruefung auf dieser Seite, kein Teil des Vertrags
/// mit dem Server. Der Server bekommt nur `AktuellesPasswort`/`NeuesPasswort` -
/// `Api.PasswortAendern` baut daraus ein frisches `PasswortAendernDto`, statt dieses
/// Formularobjekt zu serialisieren.
public sealed class PasswortAendernFormular
{
    [Required(ErrorMessage = "Aktuelles Passwort ist erforderlich")]
    public string AktuellesPasswort { get; set; } = "";

    [Required(ErrorMessage = "Neues Passwort ist erforderlich")]
    [MinLength(Passwortregeln.Mindestlaenge, ErrorMessage = "Neues Passwort muss mindestens zwölf Zeichen lang sein")]
    public string NeuesPasswort { get; set; } = "";

    [Required(ErrorMessage = "Bitte das neue Passwort wiederholen")]
    [Compare(nameof(NeuesPasswort), ErrorMessage = "Die Passwörter stimmen nicht überein")]
    public string WiederholtesPasswort { get; set; } = "";
}

public partial class PasswortAendern
{
    // Voll qualifiziert: "Api" ist zugleich der Namensraum (Fortissimo.Web.Api) und die
    // Klasse darin - im Namensraum Fortissimo.Web.Seiten gewinnt der umschliessende
    // Namensraum vor dem using, der bare Typname waere CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private FortissimoAuthStateProvider Zustand { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    private readonly PasswortAendernFormular formular = new();
    private string? fehler;
    private bool laeuft;

    private async Task Absenden()
    {
        fehler = null;
        laeuft = true;
        try
        {
            await Api.PasswortAendern(formular.AktuellesPasswort, formular.NeuesPasswort);
            // Die Token tragen die alte tokenVersion und gelten nach dem Wechsel nicht mehr -
            // also abmelden statt weiter im Mitgliederbereich zu bleiben.
            await Zustand.Abmelden();
            Rueckmeldung.Erfolg("Bitte melde dich mit dem neuen Passwort an.");
            Navigation.NavigateTo("/anmelden", replace: true);
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
        }
        finally
        {
            laeuft = false;
        }
    }
}
