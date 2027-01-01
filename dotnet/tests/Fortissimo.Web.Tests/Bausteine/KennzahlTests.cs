using Bunit;
using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// Befund B4 der Nachpruefung von 4c: `Kennzahl` war der einzige Baustein des Projekts ohne
/// eigene Testklasse - und die Zusicherungen der Nutzerseiten hingen alle am Test-Haken
/// `data-kennzahl`. Der kommt aus DEMSELBEN Parameter wie der sichtbare Text: Die Sabotage
/// "sichtbare Beschriftung und den ganzen Hinweis-Block aus dem Markup entfernen" - uebrig
/// bleibt eine nackte Zahl ohne jede Bezeichnung - liess 319 von 319 Tests gruen, weil der
/// Selektor die Kachel weiterhin fand. Diese Klasse prueft deshalb die SICHTBARE Ausgabe.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class KennzahlTests : SeitenTestBasis
{
    private IRenderedComponent<Kennzahl> Gerendert(string? hinweis = null) =>
        Render<Kennzahl>(p => p
            .Add(k => k.Wert, "46")
            .Add(k => k.Beschriftung, "Termine gesamt")
            .Add(k => k.Hinweis, hinweis));

    /// Eine Zahl ohne Bezeichnung sagt nichts - Wert und Beschriftung muessen beide
    /// sichtbar sein, nicht nur im Attribut stehen.
    [Test]
    public void Wert_und_Beschriftung_stehen_sichtbar_in_der_Kachel()
    {
        var cut = Gerendert();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("div.fs-kennzahl-wert").TextContent.Trim(), Is.EqualTo("46"));
            Assert.That(cut.Find("p.mud-typography-body2").TextContent.Trim(), Is.EqualTo("Termine gesamt"));
        });
    }

    /// Die Fussnote sagt, worauf sich die Zahl bezieht ("nur durchgeführte Termine"). Sie war
    /// bis hierher vollstaendig ungeprueft - kein Test der Reihe las sie.
    [Test]
    public void Der_Hinweis_steht_als_eigene_Fussnote_unter_der_Beschriftung()
    {
        var cut = Gerendert("nur durchgeführte Termine");

        var fussnote = cut.Find(".mud-typography-caption");
        Assert.That(fussnote.TextContent.Trim(), Is.EqualTo("nur durchgeführte Termine"));
        Assert.That(cut.Find("p.mud-typography-body2").TextContent.Trim(), Is.EqualTo("Termine gesamt"),
            "Der Hinweis tritt neben die Beschriftung, nicht an ihre Stelle.");
    }

    /// Die Gegenprobe: Ohne `Hinweis` steht keine leere Fussnote da. Sonst waere auch eine
    /// Fassung gruen, die immer eine Zeile rendert.
    [Test]
    public void Ohne_Hinweis_steht_keine_Fussnote_da()
    {
        var cut = Gerendert();

        Assert.That(cut.FindAll(".mud-typography-caption"), Is.Empty);
    }

    /// Der Haken selbst - er traegt die Zusicherungen der Statistikseiten, also muss auch er
    /// festgenagelt sein. Geprueft wird hier, dass er die Beschriftung traegt; DASS die
    /// Beschriftung sichtbar ist, sagt der erste Test dieser Klasse.
    [Test]
    public void Die_Kachel_traegt_ihre_Beschriftung_als_Auszeichnung()
    {
        var cut = Gerendert();

        Assert.That(cut.Find("div[data-kennzahl]").GetAttribute("data-kennzahl"), Is.EqualTo("Termine gesamt"));
    }
}
