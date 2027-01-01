using Fortissimo.Shared.Zeitplaene;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// <summary>
/// Zeigt die automatischen Läufe mit ihrem Zeitplan und lässt sie ein- und ausschalten oder sofort ausführen.
/// </summary>
public partial class Zeitplan
{
    // Voll qualifiziert: "Api" ist zugleich Namensraum und Klasse darin.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;

    private List<ZeitplanAufgabeDto> aufgaben = [];
    private bool laeuft = true;
    private string? fehler;
    private string? beschaeftigt;

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        fehler = await Ladehelfer.Fehlermeldung(async () => aufgaben = await Api.Zeitplaene());
        laeuft = false;
    }

    private async Task Umschalten(ZeitplanAufgabeDto aufgabe, bool aktiv)
    {
        beschaeftigt = aufgabe.Schluessel;
        try
        {
            var neu = await Api.SpeichereZeitplan(aufgabe.Schluessel, new UpdateZeitplanDto(aktiv, aufgabe.Takt));
            Ersetze(neu);
            Rueckmeldung.Erfolg(aktiv ? $"„{neu.Bezeichnung}“ ist aktiviert." : $"„{neu.Bezeichnung}“ ist deaktiviert.");
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        finally
        {
            beschaeftigt = null;
        }
    }

    private async Task Ausfuehren(ZeitplanAufgabeDto aufgabe)
    {
        var bestaetigt = await DialogService.ShowMessageBoxAsync(
            "Jetzt ausführen",
            $"„{aufgabe.Bezeichnung}“ wird jetzt einmal ausgeführt, auch wenn der Lauf ausgeschaltet ist. "
            + "Was er tut, lässt sich nicht rückgängig machen.",
            yesText: "Ausführen", cancelText: "Abbrechen");
        if (bestaetigt != true) return;

        beschaeftigt = aufgabe.Schluessel;
        try
        {
            var ergebnis = await Api.FuehreZeitplanAus(aufgabe.Schluessel);
            if (ergebnis.Erfolg) Rueckmeldung.Erfolg(ergebnis.Meldung);
            else Rueckmeldung.Fehler(ergebnis.Meldung);
            aufgaben = await Api.Zeitplaene();
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Der Lauf konnte nicht ausgeführt werden.");
        }
        finally
        {
            beschaeftigt = null;
        }
    }

    private void Ersetze(ZeitplanAufgabeDto neu)
    {
        var index = aufgaben.FindIndex(a => a.Schluessel == neu.Schluessel);
        if (index >= 0) aufgaben[index] = neu;
    }
}
