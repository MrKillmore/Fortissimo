using Bunit;
using Fortissimo.Web.Bausteine;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace Fortissimo.Web.Tests.Bausteine;

/// Nachrichtentexte kommen von anderen Mitgliedern - siehe Kommentar an
/// `TextMitLinks.razor.cs` dazu, warum hier nie `MarkupString` verwendet werden darf.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TextMitLinksTests : BunitContext
{
    [SetUp]
    public void Setup()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<TextMitLinks> Gerendert(string text) =>
        Render<TextMitLinks>(p => p.Add(c => c.Text, text));

    [Test]
    public void Macht_aus_einer_Adresse_einen_Link()
    {
        var cut = Gerendert("Siehe https://verein.de für mehr.");

        var link = cut.Find("a");
        Assert.That(link.GetAttribute("href"), Is.EqualTo("https://verein.de"));
        Assert.That(link.TextContent, Is.EqualTo("https://verein.de"));
        Assert.That(cut.Markup, Does.Contain("Siehe"));
        Assert.That(cut.Markup, Does.Contain("für mehr."));
    }

    [Test]
    public void Laesst_gewoehnlichen_Text_unveraendert()
    {
        var cut = Gerendert("Nur Text, keine Adresse.");

        Assert.That(cut.FindAll("a"), Is.Empty);
        Assert.That(cut.Markup, Does.Contain("Nur Text, keine Adresse."));
    }

    /// Spitze Klammern im Text duerfen nicht als Auszeichnung ankommen - der Text stammt
    /// von einem anderen Mitglied.
    [Test]
    public void Gibt_spitze_Klammern_als_Text_aus()
    {
        var cut = Gerendert("Vorsicht: <b>fett</b> im Text.");

        Assert.That(cut.FindAll("b"), Is.Empty);
        Assert.That(cut.Markup, Does.Contain("&lt;b&gt;fett&lt;/b&gt;"));
    }

    /// Ein Satzzeichen unmittelbar hinter der Adresse gehoert nicht in den Link.
    [TestCase("Siehe https://verein.de.", "https://verein.de")]
    [TestCase("Siehe https://verein.de/a,b und mehr", "https://verein.de/a,b")]
    public void Nimmt_das_abschliessende_Satzzeichen_nicht_mit(string text, string erwartet)
    {
        var cut = Gerendert(text);

        Assert.That(cut.Find("a").GetAttribute("href"), Is.EqualTo(erwartet));
    }
}
