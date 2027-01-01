using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

/// Die Reihenfolge stammt aus der Liste, aus der der Benutzer gekommen ist
/// (`IReihenfolgespeicher`, dieselbe `SpeicherId` wie die `Tabelle`). Kam er ohne Liste -
/// Lesezeichen, geteilter Verweis -, springt `Ersatz` ein.
///
/// Echte Verweise (`Href`) statt Klickbehandlung: Ein anklickbares Element ohne `Href` ist
/// in Chromium nicht per Tabulator erreichbar. Nebenbei laesst sich der Nachbar damit auch
/// in einem neuen Tab oeffnen.
public partial class Blaettern
{
    [Inject] private IReihenfolgespeicher Speicher { get; set; } = null!;

    [Parameter, EditorRequired] public string SpeicherId { get; set; } = null!;

    [Parameter, EditorRequired] public int AktuelleId { get; set; }

    [Parameter, EditorRequired] public Func<int, string> ZielFuer { get; set; } = null!;

    /// Wird nur gerufen, wenn die gemerkte Reihenfolge fehlt oder den aktuellen Datensatz
    /// nicht enthaelt.
    [Parameter] public Func<Task<IReadOnlyList<int>>>? Ersatz { get; set; }

    private IReadOnlyList<int>? reihenfolge;

    /// 1-basiert; 0 heisst "steht nicht in der Liste" - dann blendet sich der Baustein aus,
    /// statt eine falsche Nachbarschaft zu behaupten.
    private int Stelle => reihenfolge is null ? 0 : reihenfolge.ToList().IndexOf(AktuelleId) + 1;

    private int? Vorheriger => Stelle > 1 ? reihenfolge![Stelle - 2] : null;

    private int? Naechster => reihenfolge is not null && Stelle > 0 && Stelle < reihenfolge.Count
        ? reihenfolge[Stelle] : null;

    /// OnParametersSetAsync, nicht OnInitializedAsync: Ein Klick auf "naechster" wechselt nur
    /// den Routenparameter, die Komponente bleibt dieselbe - OnInitialized liefe kein
    /// zweites Mal, und die Stelle bliebe stehen.
    protected override async Task OnParametersSetAsync()
    {
        var gemerkt = await Speicher.Lade(SpeicherId);
        if (gemerkt is not null && gemerkt.Contains(AktuelleId))
        {
            reihenfolge = gemerkt;
            return;
        }

        if (Ersatz is null)
        {
            reihenfolge = null;
            return;
        }

        // Ein Fehler beim Nachladen darf die Detailseite nicht umreissen - dann gibt es eben
        // kein Blaettern. `Ladehelfer` waere hier falsch: er meldet einen Fehlertext, den
        // dieser Baustein nirgends zeigen kann.
        try
        {
            reihenfolge = await Ersatz();
        }
        catch (Exception)
        {
            reihenfolge = null;
        }
    }
}
