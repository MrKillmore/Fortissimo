using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

/// Rahmen fuer ein Formular mit eigener Route.
///
/// **Der Rueckgabewert von `Speichern` wird hier nicht ausgewertet** - anders als bei
/// `FormularDialog`, wo `true` den Dialog schliesst. Diese Komponente navigiert nie von
/// selbst; wohin es nach dem Speichern geht, entscheidet der Aufrufer in `Speichern`. Die
/// Signatur `Func&lt;Task&lt;bool&gt;&gt;` bleibt trotzdem, damit dieselbe Speichern-Methode
/// wahlweise in einem Dialog stehen kann.
public partial class FormularSeite
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    [Parameter, EditorRequired] public Func<Task<bool>> Speichern { get; set; } = null!;

    /// Ziel des Abbrechen-Knopfs, in aller Regel die Liste.
    [Parameter, EditorRequired] public string Zurueck { get; set; } = null!;

    [Parameter] public string SpeichernText { get; set; } = "Speichern";

    /// Das Modell fuer die Validierung des `&lt;EditForm&gt;`; ohne eigenes Modell genuegt
    /// `@this` der aufrufenden Komponente, wie bei `FormularDialog`.
    [Parameter] public object Model { get; set; } = new();

    /// CSS-Klasse auf dem `&lt;form&gt;`-Element - fuer Testselektoren wie `form.fs-kunde`.
    [Parameter] public string? Class { get; set; }

    /// Die Meldung eines gescheiterten Speicherversuchs, oder `null` - **als Abfrage, nicht
    /// als Wert**: `Fehler="@(() =&gt; fehler)"`.
    ///
    /// Warum kein schlichtes `string?`: Ein Parameter wird nur neu gesetzt, wenn die
    /// **aufrufende** Komponente rendert. Keines der fuenfzehn Formulare tut das nach dem
    /// Speichern - sie setzen ihr `fehler`-Feld und kehren zurueck. Ein Wertparameter
    /// zeigte deshalb die Meldung nie an (neun Tests wurden rot, als er zuerst so gebaut
    /// war). Dass der handgeschriebene `MudAlert` es vorher konnte, lag am `ChildContent`:
    /// Ein `RenderFragment` ist ein Delegat, das bei jedem Rendern dieser Komponente neu
    /// laeuft und dabei die aktuellen Felder seines Erzeugers liest. Genau diese
    /// Eigenschaft hat auch `Func&lt;string?&gt;` - nur ohne Markup beim Aufrufer.
    ///
    /// Angenehmer Nebeneffekt: `Fehler="@fehler"` uebersetzt nicht. Wer den Aufruf falsch
    /// schreibt, bekommt einen Uebersetzerfehler statt einer Meldung, die stumm bleibt.
    ///
    /// **Nicht fuer Ladefehler**: Ein Formular, das seine Stammdaten nicht laden konnte,
    /// meldet das am Kopf (`ladefehler`), weil es ueber den Zustand der Felder spricht,
    /// nicht ueber den Ausgang einer Handlung.
    [Parameter] public Func<string?>? Fehler { get; set; }

    /// Die Werte der Pflichtfelder dieses Formulars - nicht ihre Namen. Ist einer davon
    /// leer, bleibt der Absenden-Knopf gesperrt und ein Submit verschickt nichts. Was
    /// "leer" heisst, steht in `Pflichtfeld.Fehlt`; dort steht auch, warum `Required="true"`
    /// am Feld das nicht selbst leistet.
    [Parameter] public IReadOnlyList<string?>? Pflichtfelder { get; set; }

    /// Die Aufschrift des Rückwegs oben. Vorgabe ist "Zur Liste" - dorthin führt er in den
    /// allermeisten Fällen. Wo das Ziel keine Liste ist (der Dateibrowser kommt aus einem
    /// Reiter, die Kundenpost aus einem Termin), setzt die Seite einen eigenen Text.
    [Parameter] public string RueckwegText { get; set; } = "Zur Liste";

    /// Schaltet den Rückweg oben ab - für Formulare, die bereits einen eigenen tragen
    /// (TerminBearbeiten) oder in einem Reiter stecken, wo er falsch wäre.
    [Parameter] public bool OhneRueckweg { get; set; }

    private bool sendet;

    private bool Gesperrt => sendet || Pflichtfeld.Fehlt(Pflichtfelder);

    /// Die Pruefung am Anfang deckt beide Wege ab (Knopf-Klick und Eingabetaste): Gesperrt
    /// ist nur der Knopf, das Formular bleibt bedienbar - ohne sie koennte ein zweites
    /// Submit-Ereignis `Speichern()` erneut anstossen oder die Eingabetaste am gesperrten
    /// Knopf vorbei absenden.
    private async Task SpeichernKlick()
    {
        if (Gesperrt) return;
        sendet = true;
        try
        {
            await Speichern();
        }
        finally
        {
            sendet = false;
        }
    }
}
