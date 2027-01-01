using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

public partial class RueckfrageDialog
{
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    /// Der volle Satz, nicht nur ein Objektname - "Soll „probe.pdf" wirklich geloescht
    /// werden? Das kann nicht rueckgaengig gemacht werden."
    [Parameter, EditorRequired] public string Frage { get; set; } = null!;

    /// Was geschieht, wenn bestaetigt wird. Wirft die Aktion einen ApiFehler, bleibt der
    /// Dialog offen und zeigt die Servermeldung.
    [Parameter, EditorRequired] public Func<Task> Tun { get; set; } = null!;

    [Parameter, EditorRequired] public string ErfolgsMeldung { get; set; } = null!;

    /// Die Aufschrift des bestaetigenden Knopfes. Vorgabe "Löschen", weil das der haeufigste
    /// Fall ist - aber nicht jede unwiderrufliche Handlung ist ein Loeschen: Eine
    /// zurueckgenommene Anfrage wird zurueckgenommen, und "alle entfernen" entfernt. Die
    /// Aufschrift muss zur Frage darueber passen.
    [Parameter] public string KnopfText { get; set; } = "Löschen";

    /// Faerbt den bestaetigenden Knopf rot. **Vorgabe `true`**, weil fast jede Rueckfrage
    /// vor einem Loeschen oder Zuruecknehmen steht - wer sie abschaltet, muss einen Grund
    /// haben. Der bisher einzige: das Kopieren eines Termins ins naechste Jahr. Es braucht
    /// die Rueckfrage (ein Klick zu viel legt einen Datensatz an), vernichtet aber nichts;
    /// ein roter Knopf warnte dort vor einer Gefahr, die es nicht gibt.
    [Parameter] public bool Zerstoererisch { get; set; } = true;

    private string? fehler;

    private async Task<bool> Ausfuehren()
    {
        fehler = null;
        try
        {
            await Tun();
            Rueckmeldung.Erfolg(ErfolgsMeldung);
            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
        // Breiter als nur ApiFehler: Ein Verbindungsabbruch ist eine HttpRequestException und
        // liefe aus dem Submit-Handler heraus. Es gibt kein ErrorBoundary im Projekt; der
        // Benutzer saehe das blazor-error-ui-Band ("Reload").
        catch (Exception)
        {
            fehler = "Das hat nicht geklappt. Bitte später noch einmal versuchen.";
            return false;
        }
    }
}
