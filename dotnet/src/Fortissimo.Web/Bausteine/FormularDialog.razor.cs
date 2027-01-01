using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Bausteine;

/// Der einzige Weg, ein Formular zu zeigen - ueber `IDialogService.ShowAsync`, nie eines
/// neben einer Liste (mobile first). `Speichern` liefert `true`, wenn der Dialog schliessen
/// soll; bei `false` bleibt er offen, damit nichts Eingegebenes verloren geht.
///
/// Das `&lt;EditForm&gt;` gehoert dem Dialog selbst (siehe .razor), nicht der aufrufenden
/// Seite: Ein eigenes Formular um `ChildContent` herum haette einen zweiten, ungesperrten
/// Ausloeser (Submit per Eingabetaste) neben dem Speichern-Knopf - zwei ueberlappende
/// `Speichern()`-Aufrufe waeren moeglich.
public partial class FormularDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = null!;

    // Kein Titel-Parameter: Den Titel bekommt MudDialog ueber
    // IDialogService.ShowAsync(titel, parameter) und rendert ihn ohne eigenes TitleContent.
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter, EditorRequired] public Func<Task<bool>> Speichern { get; set; } = null!;

    /// Das Modell fuer die Formularvalidierung. Optional: Ein Dialog ohne eigene Validierung
    /// (ein reiner Bestaetigungstext) bekommt ein bedeutungsloses Platzhalterobjekt.
    [Parameter] public object Model { get; set; } = new();

    /// CSS-Klasse auf dem internen `&lt;form&gt;` - fuer Testselektoren wie `form.fs-kontakt`.
    [Parameter] public string? Class { get; set; }

    /// Beschriftung des bestaetigenden Knopfes. Ohne sie hiesse der Knopf auch bei einer
    /// Loeschrueckfrage "Speichern".
    [Parameter] public string SpeichernText { get; set; } = "Speichern";

    /// Faerbt den bestaetigenden Knopf rot: Was unwiderruflich entfernt, darf nicht wie das
    /// gewoehnliche Speichern aussehen.
    [Parameter] public bool Zerstoererisch { get; set; }

    /// Die Werte der Pflichtfelder - nicht ihre Namen. Ist einer leer, bleibt der Knopf
    /// gesperrt und ein Submit verschickt nichts. Was "leer" heisst und warum
    /// `Required="true"` am Feld das nicht selbst leistet, steht in `Pflichtfeld.Fehlt`.
    [Parameter] public IReadOnlyList<string?>? Pflichtfelder { get; set; }

    private bool sendet;

    private bool Gesperrt => sendet || Pflichtfeld.Fehlt(Pflichtfelder);

    private async Task SpeichernKlick()
    {
        // `Gesperrt` statt `sendet`: Ein <form> laesst sich per Eingabetaste absenden, am
        // gesperrten Knopf vorbei - ohne diese Zeile ginge die Anfrage trotz leerem
        // Pflichtfeld hinaus, und ein zweites Submit koennte ein laufendes Speichern
        // ueberholen.
        if (Gesperrt) return;
        sendet = true;
        try
        {
            if (await Speichern()) MudDialog.Close(DialogResult.Ok(true));
        }
        finally
        {
            sendet = false;
        }
    }
}
