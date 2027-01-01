using Bunit;
using Fortissimo.Web.Bausteine;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace Fortissimo.Web.Tests.Bausteine;

/// Der Änderungsverlauf steht als Markdown in `CHANGELOG.md` und kam bis v3.1.8 roh in der
/// Oberfläche an - `**Die Instrumente …**` mit Sternchen.
///
/// Gemessen am 2026-09-16 über alle 92 Eintragszeilen: Es kommen **nur** `**fett**` (44×)
/// und `*kursiv*` (2×) vor, kein Code, keine Links. Mehr wird deshalb nicht unterstützt -
/// eine Markdown-Bibliothek für zwei Auszeichnungen wäre ein Paket auf Vorrat.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TextMitAuszeichnungTests : BunitContext
{
    [SetUp]
    public void Setup()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<TextMitAuszeichnung> Gerendert(string text) =>
        Render<TextMitAuszeichnung>(p => p.Add(x => x.Text, text));

    [Test]
    public void Fetter_Text_wird_zu_strong()
    {
        var cut = Gerendert("Vorher **fett** nachher");
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("strong"), Has.Count.EqualTo(1));
            Assert.That(cut.Find("strong").TextContent, Is.EqualTo("fett"));
            Assert.That(cut.Markup, Does.Not.Contain("*"));
        });
    }

    [Test]
    public void Kursiver_Text_wird_zu_em()
    {
        var cut = Gerendert("Vorher *kursiv* nachher");
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("em"), Has.Count.EqualTo(1));
            Assert.That(cut.Find("em").TextContent, Is.EqualTo("kursiv"));
            Assert.That(cut.Markup, Does.Not.Contain("*"));
        });
    }

    /// Der häufigste Fall im Changelog: Fettdruck am Satzanfang, Fließtext dahinter.
    [Test]
    public void Fett_am_Anfang_und_Text_dahinter()
    {
        var cut = Gerendert("**Die Instrumente sind da.** Alle 105 Mitglieder tragen eines.");
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("strong").TextContent, Is.EqualTo("Die Instrumente sind da."));
            Assert.That(cut.Markup, Does.Contain("Alle 105 Mitglieder tragen eines."));
            Assert.That(cut.Markup, Does.Not.Contain("*"));
        });
    }

    [Test]
    public void Mehrere_Auszeichnungen_in_einer_Zeile()
    {
        var cut = Gerendert("**eins** und **zwei** und *drei*");
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("strong"), Has.Count.EqualTo(2));
            Assert.That(cut.FindAll("em"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Text_ohne_Auszeichnung_bleibt_wie_er_ist()
    {
        var cut = Gerendert("Ganz gewöhnlicher Satz.");
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("strong"), Is.Empty);
            Assert.That(cut.Markup, Does.Contain("Ganz gewöhnlicher Satz."));
        });
    }

    /// **Die Regel von `TextMitLinks`, und hier genauso wichtig**: nie über
    /// `MarkupString`. Der Text kommt zwar aus unserer eigenen `CHANGELOG.md` und nicht von
    /// einem Benutzer - aber ein Baustein, der HTML durchlässt, wird irgendwann an einer
    /// Stelle verwendet, wo es einer tut.
    [Test]
    public void Gibt_spitze_Klammern_als_Text_aus()
    {
        var cut = Gerendert("Ein <script>alert(1)</script> im Text");
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("script"), Is.Empty);
            Assert.That(cut.Markup, Does.Contain("&lt;script&gt;"));
        });
    }

    [Test]
    public void Spitze_Klammern_bleiben_auch_innerhalb_der_Auszeichnung_Text()
    {
        var cut = Gerendert("**<b>nicht fett durch HTML</b>**");
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("b"), Is.Empty);
            Assert.That(cut.Find("strong").TextContent, Is.EqualTo("<b>nicht fett durch HTML</b>"));
        });
    }

    // --- Was NICHT als Auszeichnung gelten darf -------------------------------

    /// Ein einzelnes Sternchen ohne Gegenstück ist ein Sternchen, keine Auszeichnung -
    /// im Projekt kennzeichnet es Pflichtfelder („Vortragsarten *").
    [TestCase("Pflichtfeld *")]
    [TestCase("2 * 3 = 6")]
    [TestCase("**ohne Ende")]
    public void Ein_unpaariges_Sternchen_bleibt_stehen(string text)
    {
        var cut = Gerendert(text);
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("strong"), Is.Empty);
            Assert.That(cut.FindAll("em"), Is.Empty);
            Assert.That(cut.Markup, Does.Contain("*"));
        });
    }

    /// `****` ist im Markdown leer und hier ebenfalls: Ein leeres `<strong>` wäre ein
    /// unsichtbares Element ohne Zweck.
    [Test]
    public void Leere_Auszeichnung_ergibt_kein_Element()
    {
        var cut = Gerendert("davor ****danach");
        Assert.That(cut.FindAll("strong"), Is.Empty);
    }

    [Test]
    public void Leerer_Text_ergibt_nichts()
    {
        var cut = Gerendert("");
        Assert.That(cut.Markup.Trim(), Is.Empty);
    }

    /// Fett hat Vorrang vor kursiv: `**x**` darf nicht als zwei kursive Sternchenpaare
    /// gelesen werden.
    [Test]
    public void Fett_wird_nicht_als_zweimal_kursiv_gelesen()
    {
        var cut = Gerendert("**fett**");
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("strong"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("em"), Is.Empty);
        });
    }
}
