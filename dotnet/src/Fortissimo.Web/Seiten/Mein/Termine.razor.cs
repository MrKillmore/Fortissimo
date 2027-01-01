using Fortissimo.Shared;
using Fortissimo.Shared.Mein;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Mein;

[Authorize]
public partial class Termine
{
    // Voll qualifiziert: "Api" ist zugleich Namensraum und Klasse darin; im Namensraum
    // Fortissimo.Web.Seiten.Mein gewinnt der umschliessende Namensraum vor dem using, der
    // bare Typname waere CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Dateien Dateien { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;

    /// Kommt aus MitgliedLayout: Nach einer Antwort muss das Abzeichen in der unteren
    /// Leiste nachgezogen werden, nicht nur diese Liste.
    [CascadingParameter] private Func<Task>? AbzeichenNeu { get; set; }

    private List<MeinTerminDto> termine = [];
    private bool laeuft = true;
    private string? fehler;
    private int? laufendeZusage;
    private bool druckLaeuft;

    protected override Task OnInitializedAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => termine = await Api.MeineTermine());
        laeuft = false;
    }

    private async Task Antworten(int zusageId, ZusageStatus status)
    {
        laufendeZusage = zusageId;
        try
        {
            await Api.SetzeZusage(zusageId, status);
            Rueckmeldung.Erfolg("Antwort gespeichert");
            await Laden();
            if (AbzeichenNeu is not null) await AbzeichenNeu();
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        finally
        {
            laufendeZusage = null;
        }
    }

    private async Task Kalender(MeinTerminDto eintrag)
    {
        try
        {
            var inhalt = await Api.TerminKalender(eintrag.ZusageId);
            await Dateien.Speichere($"{Dateiname(eintrag.Termin.Bezeichnung)}.ics", inhalt, "text/calendar");
        }
        catch (ApiFehler)
        {
            Rueckmeldung.Fehler("Der Kalendereintrag konnte nicht geladen werden.");
        }
    }

    /// Zeigt die Terminliste als PDF in der Vorschau; wer sie behalten oder ausdrucken will,
    /// findet die Knöpfe darin.
    private async Task Drucken()
    {
        druckLaeuft = true;
        try
        {
            var pdf = await Api.TerminlisteDrucken();
            await DialogService.ZeigePdfVorschau("Meine Termine.pdf", pdf);
        }
        catch (ApiFehler)
        {
            Rueckmeldung.Fehler("Die Terminliste konnte nicht erzeugt werden.");
        }
        finally
        {
            druckLaeuft = false;
        }
    }

    /// Sonderzeichen machen beim Speichern auf manchen Systemen Aerger.
    private static string Dateiname(string bezeichnung)
    {
        var sauber = new string(bezeichnung
            .Where(z => char.IsLetterOrDigit(z) || z is ' ' or '-')
            .ToArray()).Trim();
        return sauber.Length == 0 ? "termin" : sauber;
    }
}
