using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Bausteine;

public partial class DruckKnopf
{
    // Voll qualifiziert: "Api" ist zugleich der Namensraum und die Klasse darin - im
    // Namensraum Fortissimo.Web.Bausteine gewinnt sonst der umschliessende (CS0118).
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;

    [Parameter, EditorRequired] public string Titel { get; set; } = null!;

    /// Erst beim Klick ausgewertet, nicht beim Rendern: Sichtbare Spalten und gefilterte
    /// Zeilen aendern sich, waehrend der Knopf dasteht.
    [Parameter, EditorRequired] public Func<List<string>> Spalten { get; set; } = null!;

    [Parameter, EditorRequired] public Func<List<List<string>>> Zeilen { get; set; } = null!;

    /// Optional: Woran das erzeugte PDF aus der Vorschau heraus angehängt werden darf.
    [Parameter] public Druckziel? Ziel { get; set; }

    /// Die Aufschrift. Vorgabe ist "Drucken" - ueberall dort, wo der Knopf allein ueber
    /// einer Liste steht. Stehen ZWEI Druckknoepfe nebeneinander (Mitgliederliste: die
    /// Liste selbst und die Aemterverteilung), braucht der zweite einen eigenen Namen,
    /// sonst sind beide "Drucken".
    [Parameter] public string Beschriftung { get; set; } = "Drucken";

    private bool laeuft;

    /// <summary>
    /// Das erzeugte PDF erscheint zuerst im Vorschaufenster; wer es behalten will, findet
    /// den Knopf darin.
    ///
    /// **Bis v3.1.13 lief es unmittelbar in den Download-Ordner.** Wer nur nachsehen
    /// wollte, ob die richtigen Spalten drin sind, sammelte dort Dateien an - ein Klick,
    /// den man nicht zurücknehmen kann. Der Nutzer hat das am 2026-09-16 abgestellt:
    /// „dass erst ein preview angezeigt wird und nicht gleich ein pdf-download gemacht
    /// wird".
    /// </summary>
    private async Task Drucken()
    {
        laeuft = true;
        try
        {
            var pdf = await Api.DruckeListe(Titel, Spalten(), Zeilen());
            await DialogService.ZeigePdfVorschau($"{Titel}.pdf", pdf, Ziel);
        }
        catch (Exception)
        {
            // Bewusst still: Der Knopf ist eine Bequemlichkeit, kein kritischer Pfad. Eine rote
            // Meldung stuende ueber der Liste, die weiterhin vollstaendig auf dem Schirm steht.
        }
        finally
        {
            laeuft = false;
        }
    }
}
