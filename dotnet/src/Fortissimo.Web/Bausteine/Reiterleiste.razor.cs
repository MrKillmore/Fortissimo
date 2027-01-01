using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

public partial class Reiterleiste
{
    private readonly List<Reiterblatt> blaetter = [];

    /// Eigene Kennung je Leiste, damit die Verweise zwischen Reiter und Panel eindeutig
    /// bleiben, wenn zwei Leisten auf einer Seite stehen.
    private readonly string kennung = $"reiter-{Guid.NewGuid():N}"[..14];

    private string Kennung => kennung;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// Beschriftung der Leiste fuer Vorleseprogramme - "Bereiche des Termins" sagt mehr
    /// als "Reiter".
    [Parameter, EditorRequired] public string Beschriftung { get; set; } = null!;

    /// Das gewaehlte Blatt. Zweiweg-gebunden, damit die Seite mitbekommt, wohin gewechselt
    /// wurde - etwa um die Daten dieses Bereichs erst dann zu laden.
    [Parameter] public int Aktiv { get; set; }

    [Parameter] public EventCallback<int> AktivChanged { get; set; }

    /// Faellt ein Blatt weg, waehrend es gewaehlt war, rutscht die Auswahl auf das letzte
    /// vorhandene - sonst zeigte die Leiste ins Leere.
    private int Gewaehlt => Math.Clamp(Aktiv, 0, Math.Max(blaetter.Count - 1, 0));

    /// `aria-controls` steht NUR am gewaehlten Reiter: Nur dessen Panel ist ueberhaupt im
    /// DOM (die anderen Blaetter rendern nicht), und ein Verweis auf eine nicht vorhandene
    /// Kennung ist ein toter Verweis - manche Vorleseprogramme melden ihn als Fehler.
    private Dictionary<string, object> Auszeichnung(int index)
    {
        var a = new Dictionary<string, object>
        {
            ["role"] = "tab",
            ["id"] = $"{kennung}-tab-{index}",
            ["aria-selected"] = index == Gewaehlt ? "true" : "false",
        };
        if (index == Gewaehlt) a["aria-controls"] = $"{kennung}-panel-{index}";
        return a;
    }

    internal void Anmelden(Reiterblatt blatt)
    {
        blaetter.Add(blatt);
        StateHasChanged();
    }

    internal void Abmelden(Reiterblatt blatt)
    {
        blaetter.Remove(blatt);
        StateHasChanged();
    }

    /// Ruft ein Blatt, wenn sich seine Beschriftung geaendert hat ("Dateien (3)" wird zu
    /// "Dateien (4)"). Ohne das bliebe der Knopf auf dem alten Text stehen - er wird hier
    /// gerendert, nicht im Blatt.
    internal void Beschriftungsaenderung() => StateHasChanged();

    private async Task Waehle(int index)
    {
        if (index == Aktiv) return;
        Aktiv = index;
        await AktivChanged.InvokeAsync(index);
    }
}
