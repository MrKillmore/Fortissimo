using Fortissimo.Shared.Termine;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// <summary>
/// Stellt die Seite dar, auf der die Vorabbenachrichtigung zu einem Termin verfasst und gesendet wird.
/// </summary>
public partial class TerminVorabbenachrichtigung
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// <summary>
    /// Die Id des Termins, zu dem benachrichtigt wird.
    /// </summary>
    [Parameter] public int TerminId { get; set; }

    private VorabbenachrichtigungVorschauDto? vorschau;
    private string? vortext;
    private string? terminKopf;
    private bool laeuft = true;
    private string? ladefehler;
    private string? sendefehler;

    /// <summary>
    /// Die Adresse des Termins, zu dem die Seite zurückführt.
    /// </summary>
    private string Zurueck => $"/termine/{TerminId}/bearbeiten";

    private string? Untertitel => terminKopf;

    private string EmpfaengerText => vorschau is { Empfaenger: 1 }
        ? "1 Mitglied (alle mit einer Zusage an diesem Termin)"
        : $"{vorschau?.Empfaenger ?? 0} Mitglieder (alle mit einer Zusage an diesem Termin)";

    private string SendenText => vorschau switch
    {
        { Empfaenger: 1 } => "An 1 Mitglied senden",
        { } v => $"An {v.Empfaenger} Mitglieder senden",
        _ => "Senden",
    };

    /// <inheritdoc/>
    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        ladefehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            var termin = await Api.Termin(TerminId);
            terminKopf = $"{termin.Bezeichnung}, {Anzeige.Tagesdatum(termin.Datum)}";
            vorschau = await Api.VorabbenachrichtigungVorschau(TerminId, vortext);
        });
        laeuft = false;
    }

    /// <summary>
    /// Übernimmt den Vortext und aktualisiert die Vorschau.
    /// </summary>
    /// <param name="neuerText">Der eingegebene Vortext.</param>
    /// <returns>Eine Task, die den asynchronen Vorgang darstellt.</returns>
    private async Task VortextGeaendert(string? neuerText)
    {
        vortext = neuerText;
        sendefehler = null;
        try
        {
            vorschau = await Api.VorabbenachrichtigungVorschau(TerminId, vortext);
        }
        catch (ApiFehler e)
        {
            sendefehler = e.Message;
        }
        catch (Exception)
        {
            sendefehler = "Die Vorschau konnte nicht aktualisiert werden.";
        }
    }

    /// <summary>
    /// Sendet die Vorabbenachrichtigung und kehrt zum Termin zurück.
    /// </summary>
    /// <returns>Eine Task, deren Ergebnis angibt, ob das Senden gelang.</returns>
    private async Task<bool> Senden()
    {
        sendefehler = null;
        try
        {
            var ergebnis = await Api.VorabbenachrichtigungSenden(TerminId, vortext);
            Rueckmeldung.Erfolg(ergebnis.Empfaenger == 1
                ? "Vorabbenachrichtigung an 1 Mitglied gesendet."
                : $"Vorabbenachrichtigung an {ergebnis.Empfaenger} Mitglieder gesendet.");
            Navigation.NavigateTo(Zurueck);
            return true;
        }
        catch (ApiFehler e)
        {
            sendefehler = e.Message;
            return false;
        }
        catch (Exception)
        {
            sendefehler = "Die Vorabbenachrichtigung konnte nicht gesendet werden. Bitte später noch einmal versuchen.";
            return false;
        }
    }
}
