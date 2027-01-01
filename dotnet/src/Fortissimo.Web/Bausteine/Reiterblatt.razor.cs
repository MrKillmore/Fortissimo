using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

public partial class Reiterblatt : IDisposable
{
    private string? letzterText;

    [CascadingParameter] private Reiterleiste Leiste { get; set; } = null!;

    [Parameter, EditorRequired] public string Text { get; set; } = null!;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// Das Blatt legt seinen Inhalt in eine weisse `Flaeche` - die eine Flaechenform der
    /// Anwendung. **Ausnahme fuer Inhalte, die ihre eigene mitbringen**: jedes
    /// `FormularSeite`, die Statistikkarten, die Vereinsdaten-Bloecke. Zwei Flaechen
    /// ineinander ergaeben doppelten Schatten und doppelten Innenabstand.
    [Parameter] public bool OhneFlaeche { get; set; }

    protected override void OnInitialized()
    {
        Leiste.Anmelden(this);
        letzterText = Text;
    }

    /// Nur bei echter Aenderung melden - ein bedingungsloser Ruf brachte die Leiste und
    /// ihre Blaetter in eine gegenseitige Renderschleife.
    protected override void OnParametersSet()
    {
        if (Text == letzterText) return;
        letzterText = Text;
        Leiste.Beschriftungsaenderung();
    }

    public void Dispose() => Leiste.Abmelden(this);
}
