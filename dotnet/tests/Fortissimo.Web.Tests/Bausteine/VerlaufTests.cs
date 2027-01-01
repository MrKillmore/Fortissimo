using Bunit;
using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// Der Verlauf zeichnet eine Entwicklung ueber die Zeit. Die Punktlisten sind gegen die
/// Formel in `Diagrammrechnung.LinienPunkte` gerechnet (Breite 600, Rand 4) und beim
/// ersten Lauf gegen die tatsaechliche Ausgabe geprueft.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class VerlaufTests : SeitenTestBasis
{
    private IRenderedComponent<Verlauf> Gerendert(params Verlaufspunkt[] punkte) =>
        Render<Verlauf>(p => p.Add(x => x.Punkte, punkte));

    [Test]
    public void Die_Linie_verteilt_die_Punkte_ueber_die_Breite()
    {
        var cut = Gerendert(new("2024", 10), new("2025", 20), new("2026", 30));

        // Breite 600, Hoehe 130, Rand 4: X bei 0 / 300 / 600; Y von unten nach oben.
        Assert.That(cut.Find("polyline").GetAttribute("points"), Is.EqualTo("0,126 300,65 600,4"));
    }

    /// **Die Zusicherung auf das Zahlenformat einer Pfadangabe.** In `points` trennt das
    /// Komma bereits X von Y - ein deutsches Dezimalkomma machte aus zwei Punkten vier
    /// und den Verlauf unlesbar. Der Test faehrt unter der Kultur, die Program.cs im
    /// Betrieb festnagelt, und benutzt Werte mit echten Nachkommastellen: Eine Spanne von
    /// 3 auf eine Nutzhoehe von 122 geht nicht auf.
    [TestCase("de-DE")]
    [TestCase("fr-FR")]
    public void Die_Pfadangabe_traegt_Punkte_als_Dezimaltrennzeichen(string kultur)
    {
        var vorher = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(kultur);
            var cut = Gerendert(new("2024", 1), new("2025", 3), new("2026", 4));

            var punkte = cut.Find("polyline").GetAttribute("points")!;
            Assert.Multiple(() =>
            {
                // 1 -> 126; 3 -> 4 + 122 - (2/3)*122 = 44,667; 4 -> 4.
                Assert.That(punkte, Is.EqualTo("0,126 300,44.667 600,4"));
                // Genau drei Kommata - eines je Punkt. Mit `ToString()` waeren es fuenf,
                // und das SVG zeichnete Unsinn statt gar nichts: der stille Fehler.
                Assert.That(punkte.Count(z => z == ','), Is.EqualTo(3));
                Assert.That(cut.Find("polygon").GetAttribute("points"), Does.Contain("300,44.667"));
                Assert.That(cut.Find("circle").GetAttribute("cy"), Is.EqualTo("4"));
            });
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = vorher;
        }
    }

    [Test]
    public void Die_Flaeche_ist_die_Linie_unten_herum_geschlossen() =>
        Assert.That(Gerendert(new("2025", 10), new("2026", 20)).Find("polygon").GetAttribute("points"),
            Is.EqualTo("0,130 0,126 600,4 600,130"));

    [Test]
    public void Der_letzte_Punkt_ist_hervorgehoben()
    {
        var cut = Gerendert(new("2025", 10), new("2026", 20));

        var punkt = cut.Find("circle");
        Assert.Multiple(() =>
        {
            Assert.That(punkt.GetAttribute("cx"), Is.EqualTo("600"));
            Assert.That(punkt.GetAttribute("cy"), Is.EqualTo("4"));
        });
    }

    [Test]
    public void Die_Raender_tragen_das_erste_und_das_letzte_Label()
    {
        var cut = Gerendert(new("2019", 1), new("2022", 2), new("2026", 3));

        var beschriftungen = cut.FindAll("div.d-flex .fs-balken-zahl").Select(e => e.TextContent.Trim()).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(beschriftungen, Is.EqualTo(new[] { "2019", "2026" }));
            // Das mittlere Label steht NICHT an der Achse - nur im aria-label.
            Assert.That(cut.Find("svg").GetAttribute("aria-label"), Does.Contain("2022: 2"));
        });
    }

    [Test]
    public void Alle_Werte_stehen_im_aria_label() =>
        Assert.That(Gerendert(new("2025", 10), new("2026", 20)).Find("svg").GetAttribute("aria-label"),
            Is.EqualTo("2025: 10, 2026: 20"));

    [Test]
    public void Ein_einzelner_Punkt_steht_in_der_Mitte()
    {
        var cut = Gerendert(new Verlaufspunkt("2026", 7));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("polyline").GetAttribute("points"), Is.EqualTo("300,65"));
            // Und kein zweites Label an der Achse.
            Assert.That(cut.FindAll("div.d-flex .fs-balken-zahl"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Ohne_Punkte_steht_ein_Satz()
    {
        var cut = Gerendert();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Keine Daten vorhanden."));
            Assert.That(cut.FindAll("svg"), Is.Empty);
        });
    }

    [Test]
    public void Eine_Farbklasse_faerbt_Linie_Flaeche_und_Punkt()
    {
        var cut = Render<Verlauf>(p => p
            .Add(x => x.Punkte, new Verlaufspunkt[] { new("2025", 1), new("2026", 2) })
            .Add(x => x.Farbklasse, "fs-farbe-gut"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("polyline").GetAttribute("class"), Does.Contain("fs-farbe-gut"));
            Assert.That(cut.Find("polygon").GetAttribute("class"), Does.Contain("fs-farbe-gut"));
            Assert.That(cut.Find("circle").GetAttribute("class"), Does.Contain("fs-farbe-gut"));
        });
    }
}
