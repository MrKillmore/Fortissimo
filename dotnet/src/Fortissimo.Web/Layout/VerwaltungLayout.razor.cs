using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Layout;

/// Die Seitenleiste der Verwaltung. Gegenstueck zu MitgliedLayout, das im
/// Mitgliederbereich die untere Reiterleiste traegt.
public partial class VerwaltungLayout
{
    // Offen als Ausgangszustand: Auf breiten Schirmen soll die Leiste stehen. Unterhalb
    // des Breakpoints schliesst MudDrawer sie im Responsive-Betrieb von selbst wieder.
    private bool leisteOffen = true;

    private void LeisteUmschalten() => leisteOffen = !leisteOffen;

    [Inject] private Vereinsangaben Angaben { get; set; } = null!;

    /// Der Name des Vereins in der Kopfleiste - nicht "Fortissimo".
    ///
    /// „der eingegebene vereinsname sollte in der Top-Bar erscheinen - dann entfaellt
    /// 'Fortissimo' als Bezeichnung - das steht ja immer noch in der Sidebar und ist im
    /// Logo" (Nutzer am 2026-09-15). Die Quelle ist die Umgebungsvariable `VEREINSNAME`
    /// des Containers, nicht die Vereinsdaten-Tabelle - ebenfalls seine Entscheidung.
    ///
    /// Solange die Antwort unterwegs ist, steht hier nichts: Erst "Fortissimo" zu zeigen
    /// und es dann auszutauschen waere ein sichtbares Zucken bei jedem Seitenaufbau.
    private string? vereinsname;

    protected override async Task OnInitializedAsync()
    {
        Anzeige.Geaendert += Neuzeichnen;
        vereinsname = (await Angaben.Hole())?.Vereinsname;
    }

    /// Das Abzeichen in der Kopfleiste dreht sich, solange irgendein `Ladezustand` auf der
    /// Seite laeuft. Das Ereignis kommt aus dem Renderlauf einer anderen Komponente -
    /// deshalb `InvokeAsync`: Es setzt das Neuzeichnen hinter den laufenden Zyklus, statt
    /// mitten hinein. Ohne das ist ein Rendern waehrend des Renderns moeglich.
    /// Angemeldet wird es in `OnInitializedAsync` oben.
    private void Neuzeichnen() => InvokeAsync(StateHasChanged);

    public void Dispose() => Anzeige.Geaendert -= Neuzeichnen;
}
