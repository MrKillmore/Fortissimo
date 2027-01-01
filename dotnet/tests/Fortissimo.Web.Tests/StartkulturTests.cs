namespace Fortissimo.Web.Tests;

/// <summary>
/// **Die Oberflaeche startet in JEDER Spracheinstellung des Browsers.**
///
/// Am 2026-10-03 gemeldet: In manchen Browsern - "meistens Windows" - kam die Anwendung
/// ueber "Fortissimo wird geladen …" nicht hinaus und zeigte nur noch das Fehlerband.
///
/// **Was dahintersteckt:** Blazor WebAssembly laedt beim Start EINE von drei
/// ICU-Teildateien, und welche, entscheidet es anhand der Browsersprache -
/// `icudt_EFIGS.dat` (Englisch, Franzoesisch, Italienisch, Deutsch, Spanisch),
/// `icudt_CJK.dat` oder `icudt_no_CJK.dat`. Danach setzt `Program.cs` die Kultur fest auf
/// `de-DE`. Passt beides nicht zusammen, wertet Blazor das als Kulturwechsel zur Laufzeit
/// und bricht den Start ab:
///
/// > Blazor detected a change in the application's culture that is not supported with the
/// > current project configuration.
///
/// Gemessen am 2026-10-03 mit erzwungener Browsersprache: `zh-CN` laedt `icudt_CJK` und
/// bricht, `pl-PL` laedt `icudt_no_CJK` und bricht ebenso. **Betroffen ist also jede
/// Sprache ausser den fuenf in EFIGS** - das ist der Grund, warum es "meistens Windows"
/// traf und im deutschen Alltag niemandem auffiel.
///
/// **Die Loesung steht in `index.html`**, nicht im C#: `Blazor.start({ applicationCulture:
/// 'de-DE' })` legt die Kultur fest, BEVOR die ICU-Datei gewaehlt wird. Blazor laedt dann
/// immer EFIGS, und es gibt keinen Wechsel mehr. Die von der Fehlermeldung selbst
/// vorgeschlagene Alternative - `BlazorWebAssemblyLoadAllGlobalizationData` - waere die
/// teurere: Sie laedt die vollstaendigen ICU-Daten statt der kleinsten Teildatei
/// (143 KB brotli), und gebraucht wuerde sie nur, wenn die Sprache zur Laufzeit wechseln
/// soll. Sie soll es nicht: Der Verein ist deutschsprachig.
///
/// **Warum ein Test ueber eine HTML-Datei und kein bUnit-Test:** Der Startaufruf liegt
/// ausserhalb von allem, was bUnit rendert - er ist die Bruecke zwischen Browser und
/// Laufzeit. Ein Test kann hier nur festhalten, DASS die Entscheidung in der Datei steht;
/// dass sie wirkt, ist im Browser gemessen (siehe oben). Ohne diesen Test verschwaende ein
/// spaeteres Aufraeumen der `index.html` die Zeile, und der Ausfall kaeme zurueck - bei
/// genau den Benutzern, die ihn nicht melden koennen, weil bei ihnen nichts laedt.
/// </summary>
public class StartkulturTests
{
    private static string IndexHtml()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "Fortissimo.Web", "wwwroot", "index.html")))
            dir = dir.Parent;
        var pfad = dir is null
            ? throw new InvalidOperationException("index.html der Oberflaeche nicht gefunden")
            : Path.Combine(dir.FullName, "src", "Fortissimo.Web", "wwwroot", "index.html");
        return File.ReadAllText(pfad);
    }

    /// Der Kern: Die Kultur steht fest, bevor Blazor die ICU-Datei waehlt.
    [Test]
    public void Der_Start_legt_die_Kultur_auf_de_DE_fest()
    {
        var html = IndexHtml();

        Assert.That(html, Does.Contain("applicationCulture: 'de-DE'"),
            "ohne feste Startkultur waehlt Blazor die ICU-Datei nach der Browsersprache "
            + "und bricht bei allem ausser Deutsch, Englisch, Franzoesisch, Italienisch und Spanisch ab");
    }

    /// `applicationCulture` wirkt nur ueber `Blazor.start(...)`, und das gibt es nur ohne
    /// Selbststart. Steht `autostart="false"` nicht da, startet Blazor von selbst - mit der
    /// Browsersprache, und der Aufruf darunter kommt zu spaet.
    [Test]
    public void Der_Selbststart_ist_abgeschaltet()
    {
        var html = IndexHtml();

        Assert.Multiple(() =>
        {
            Assert.That(html, Does.Contain("autostart=\"false\""));
            Assert.That(html, Does.Contain("Blazor.start("));
        });
    }

    /// Abwesenheitszusicherung: Die teure Variante ist NICHT noetig und soll nicht
    /// unbemerkt dazukommen - sie laedt die vollstaendigen ICU-Daten statt der kleinsten
    /// Teildatei. Wer sie doch braucht (Sprachwechsel zur Laufzeit), aendert diesen Test
    /// mit Ansage.
    [Test]
    public void Die_vollstaendigen_Globalisierungsdaten_werden_nicht_geladen()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "Fortissimo.Web", "Fortissimo.Web.csproj")))
            dir = dir.Parent;
        var csproj = File.ReadAllText(Path.Combine(dir!.FullName, "src", "Fortissimo.Web", "Fortissimo.Web.csproj"));

        Assert.That(csproj, Does.Not.Contain("BlazorWebAssemblyLoadAllGlobalizationData"));
    }
}
