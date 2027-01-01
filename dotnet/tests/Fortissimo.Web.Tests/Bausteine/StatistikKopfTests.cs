using Bunit;
using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// Der geteilte Kopf der sieben Statistik-Seiten. Er ist ein Baustein und kein
/// verschachteltes Layout - siehe die Begruendung in StatistikKopf.razor.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class StatistikKopfTests : SeitenTestBasis
{
    [Test]
    public void Alle_sieben_Bereiche_stehen_da()
    {
        var cut = Render<StatistikKopf>(p => p.Add(x => x.Aktiv, "mitglieder"));

        var ziele = cut.FindAll("nav a").Select(a => a.GetAttribute("href")).ToList();
        Assert.That(ziele, Is.EqualTo(new[]
        {
            "/statistik", "/statistik/mitglieder", "/statistik/termine",
            "/statistik/zuverlaessigkeit", "/statistik/probenplanung",
            "/statistik/ausruestung", "/statistik/notenarchiv",
        }));
    }

    [Test]
    public void Genau_einer_ist_als_aktuelle_Seite_ausgezeichnet()
    {
        var cut = Render<StatistikKopf>(p => p.Add(x => x.Aktiv, "termine"));

        var aktuell = cut.FindAll("nav a[aria-current='page']");
        Assert.Multiple(() =>
        {
            Assert.That(aktuell, Has.Count.EqualTo(1));
            Assert.That(aktuell[0].GetAttribute("href"), Is.EqualTo("/statistik/termine"));
            // Der Zustand haengt nicht ALLEIN an der Farbe: aria-current sagt es auch.
            Assert.That(aktuell[0].GetAttribute("class"), Does.Contain("mud-button-filled"));
        });
    }

    [Test]
    public void Eine_unbekannte_Kennung_hebt_nichts_hervor() =>
        // Ein Tippfehler faellt so beim ersten Blick auf, statt still den falschen
        // Bereich hervorzuheben.
        Assert.That(Render<StatistikKopf>(p => p.Add(x => x.Aktiv, "tippfehler"))
            .FindAll("nav a[aria-current='page']"), Is.Empty);

    [Test]
    public void Die_Ueberschrift_steht_im_Kopf() =>
        Assert.That(Render<StatistikKopf>(p => p.Add(x => x.Aktiv, "uebersicht"))
            .Find("h1").TextContent, Is.EqualTo("Statistik"));
}
