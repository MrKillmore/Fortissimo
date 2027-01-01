using Fortissimo.Shared.Auth;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Oeffentlich;

/// Den Link zum Zuruecksetzen anfordern - ohne Anmeldung, denn wer sein Passwort vergessen
/// hat, kommt gerade nicht hinein.
public partial class PasswortVergessen
{
    // Voll qualifiziert: siehe Anmelden.razor.cs (CS0118).
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    /// Das Server-DTO als Formularmodell - es traegt genau ein Feld und genau die
    /// Pruefungen, die auch der Server anwendet ([Required], [EmailAddress]). Kein eigenes
    /// Modell wie bei `PasswortAendern`: Dort kam ein Wiederholungsfeld hinzu, das nicht
    /// Teil des Vertrags ist; hier gibt es nichts hinzuzufuegen.
    private readonly PasswortVergessenDto formular = new() { Email = "" };

    private string? meldung;
    private string? fehler;
    private bool laeuft;

    private async Task Absenden()
    {
        fehler = null;
        laeuft = true;
        try
        {
            // Die Meldung des Servers, nicht eine eigene: Sie ist fuer jede Adresse
            // dieselbe und sagt deshalb nichts darueber aus, ob ein Konto existiert.
            meldung = (await Api.PasswortVergessen(formular.Email)).Meldung;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
        }
        catch (Exception)
        {
            // Netzwerkfehler, Zeitueberschreitung, unlesbare Antwort - alles, was keine
            // Servermeldung mitbringt.
            fehler = "Die Anfrage konnte nicht verarbeitet werden. Bitte versuche es später erneut.";
        }
        finally
        {
            laeuft = false;
        }
    }
}
