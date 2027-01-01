using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Bausteine;

/// <summary>
/// Druckt Stammblätter - für einen Datensatz, für eine Auswahl oder für alle.
///
/// „Einer / Auswahl / alle" ist **kein** Merkmal des Ausdrucks, sondern nur die Zahl der
/// übergebenen Ids; deshalb gibt es genau einen Knopf und nicht drei. Wer ihn auf einer
/// Formularseite einsetzt, reicht eine Id herein, wer ihn über einer Liste einsetzt, die
/// gefilterten oder markierten.
///
/// Eigener Baustein und nicht ein paar Zeilen in der jeweiligen Seite: Mitglieder- und
/// Kundenliste brauchen dasselbe, und das Ergebnis geht in beiden Fällen in die Vorschau,
/// nicht in den Download-Ordner.
/// </summary>
public partial class StammblattKnopf
{
    // Voll qualifiziert: "Api" ist zugleich Namensraum und Klasse darin - im Namensraum
    // Fortissimo.Web.Bausteine waere der bare Name CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    /// `mitglieder` oder `kunden` - bestimmt den Endpunkt und die Überschrift des Blattes.
    [Parameter, EditorRequired] public Stammblattart Art { get; set; }

    /// <summary>
    /// Erst beim Klick ausgewertet, nicht beim Rendern: Die gefilterte Menge ändert sich,
    /// während der Knopf dasteht - dieselbe Überlegung wie bei `DruckKnopf.Zeilen`.
    /// </summary>
    [Parameter, EditorRequired] public Func<List<int>> Ids { get; set; } = null!;

    /// Aufschrift. Auf einer Formularseite steht dort „Stammblatt", über einer Liste
    /// „Stammblätter" - das ist der einzige Unterschied.
    [Parameter] public string Beschriftung { get; set; } = "Stammblätter";

    /// Optional: Woran das erzeugte PDF aus der Vorschau heraus abgelegt werden darf.
    /// Sinnvoll nur beim Druck EINES Datensatzes - ein Sammelblatt gehört an keinen.
    [Parameter] public Druckziel? Ziel { get; set; }

    private bool laeuft;

    private async Task Drucken()
    {
        var ids = Ids();
        if (ids.Count == 0)
        {
            // Ein stiller Knopf, der nichts tut, sieht aus wie ein Fehler. Die Ursache ist
            // hier immer dieselbe: Der Filter lässt nichts übrig.
            Rueckmeldung.Fehler("Zu dieser Auswahl gibt es keine Datensätze.");
            return;
        }

        laeuft = true;
        try
        {
            var pdf = await Api.Stammblaetter(Art, ids);
            await DialogService.ZeigePdfVorschau($"{Beschriftung}.pdf", pdf, Ziel);
        }
        catch (ApiFehler e)
        {
            // Anders als beim Listendruck NICHT still: Der Server weist hier fachlich ab -
            // etwa, wenn jemand mehr als 500 Blätter auf einmal will. Diese Meldung sagt,
            // was zu tun ist, und darf nicht verschluckt werden.
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Die Stammblätter konnten nicht erzeugt werden.");
        }
        finally
        {
            laeuft = false;
        }
    }
}

public enum Stammblattart
{
    Mitglieder,
    Kunden,
}
