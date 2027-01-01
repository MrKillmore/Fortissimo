using Fortissimo.Web.Api;
using Fortissimo.Web.Common;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class KundenpostFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// Wohin nach dem Senden und beim Abbrechen - der Abrechnungsreiter des Termins.
    [Parameter, EditorRequired] public string Zurueck { get; set; } = "";

    [Parameter, EditorRequired] public Kundenpostart Art { get; set; }

    /// Die Id des VORGANGS (Rechnung oder Spielauftrag), nicht die des Termins.
    [Parameter, EditorRequired] public int VorgangId { get; set; }

    /// Kommt aus dem Serverentwurf und ist nicht aenderbar - wer die Adresse aendern will,
    /// aendert sie beim Kunden.
    [Parameter, EditorRequired] public string Empfaenger { get; set; } = null!;

    [Parameter, EditorRequired] public string Betreff { get; set; } = null!;

    [Parameter, EditorRequired] public string Text { get; set; } = null!;

    private string betreff = "";
    private string text = "";
    private string? fehler;

    /// Nur beim ersten Parametersatz uebernehmen - sonst wuerfe ein Rendern der
    /// Elternkomponente die halbfertige Formulierung zurueck.
    private bool uebernommen;

    protected override void OnParametersSet()
    {
        if (uebernommen) return;
        uebernommen = true;
        betreff = Betreff;
        text = Text;
    }

    private async Task<bool> Senden()
    {
        fehler = null;
        try
        {
            await Api.KundenpostSenden(Art, VorgangId, betreff, text);
            Rueckmeldung.Erfolg($"Mail an {Empfaenger} versendet.");
            Navigation.NavigateTo(Zurueck);
            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
        catch (Exception)
        {
            fehler = "Die Mail konnte nicht versendet werden. Bitte später noch einmal versuchen.";
            return false;
        }
    }
}
