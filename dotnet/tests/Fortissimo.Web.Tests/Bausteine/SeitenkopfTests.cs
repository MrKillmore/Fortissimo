using Bunit;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Tests.Bausteine;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class SeitenkopfTests : SeitenTestBasis
{
    /// Das <h1> ist keine Geschmacksfrage: Routes.razor setzt nach jedem Seitenwechsel den
    /// Fokus auf "h1" (<FocusOnNavigate Selector="h1" />). Eine Seite ohne h1 liesse den
    /// Fokus am alten Ort stehen - fuer Tastatur- und Vorlesebedienung ein Sackgasse.
    [Test]
    public void Der_Titel_steht_in_einem_h1()
    {
        var cut = Render<Seitenkopf>(p => p.Add(k => k.Titel, "Protokoll"));
        Assert.That(cut.Find("h1").TextContent.Trim(), Is.EqualTo("Protokoll"));
    }

    [Test]
    public void Ohne_Untertitel_und_Aktionen_steht_nur_die_Ueberschrift()
    {
        var cut = Render<Seitenkopf>(p => p.Add(k => k.Titel, "Protokoll"));
        Assert.That(cut.FindAll("header > div"), Has.Count.EqualTo(1));
        Assert.That(cut.Find("header").TextContent.Trim(), Is.EqualTo("Protokoll"));
    }

    [Test]
    public void Untertitel_und_Aktionen_erscheinen()
    {
        var cut = Render<Seitenkopf>(p => p
            .Add(k => k.Titel, "Protokoll")
            .Add(k => k.Untertitel, "Was das System getan hat")
            .Add(k => k.Aktionen, (RenderFragment)(b => b.AddMarkupContent(0, "<button id=\"tat\">Tun</button>"))));

        Assert.That(cut.Find("header").TextContent, Does.Contain("Was das System getan hat"));
        Assert.That(cut.FindAll("#tat"), Has.Count.EqualTo(1));
    }
}
