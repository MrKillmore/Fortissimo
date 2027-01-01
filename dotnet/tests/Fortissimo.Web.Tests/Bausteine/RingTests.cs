using Bunit;
using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// Der Ring zeichnet Anteile an einem Ganzen. Geprueft wird beides: dass die Bogenlaengen
/// stimmen - und dass sie als gueltiges SVG dastehen. Das zweite ist der schwerere Teil,
/// weil eine falsch formatierte Zahl im Test genauso aussieht wie im Betrieb, solange der
/// Test dieselbe falsche Zeichenkette erwartet.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class RingTests : SeitenTestBasis
{
    private IRenderedComponent<Ring> Gerendert(params Balken[] daten) =>
        Render<Ring>(p => p.Add(x => x.Daten, daten));

    [Test]
    public void Jede_Kategorie_bekommt_ihr_Segment()
    {
        var cut = Gerendert(new("Männlich", 1), new("Weiblich", 3));

        var kreise = cut.FindAll("circle");
        Assert.Multiple(() =>
        {
            Assert.That(kreise, Has.Count.EqualTo(2));
            // 1:3 bei einem Umfang von 2*pi*60 = 376,991: 94,248 und 282,743.
            Assert.That(kreise[0].GetAttribute("stroke-dasharray"), Is.EqualTo("94.248 282.743"));
            Assert.That(kreise[1].GetAttribute("stroke-dasharray"), Is.EqualTo("282.743 94.248"));
            // Jedes Segment steht hinter dem vorherigen.
            Assert.That(kreise[1].GetAttribute("stroke-dashoffset"), Is.EqualTo("-94.248"));
            // Verschiedene Farben - sonst waere der Ring ein Kreis.
            Assert.That(kreise[0].GetAttribute("class"), Is.Not.EqualTo(kreise[1].GetAttribute("class")));
            // **Die STRICHfamilie, und `fill="none"` bleibt stehen** (Befund S2-4): Eine
            // Klasse, die auch `fill` setzt, machte aus dem Ring eine gefuellte Scheibe -
            // im Browser gemessen, von keinem anderen Test sichtbar.
            Assert.That(kreise[0].GetAttribute("class"), Does.StartWith("fs-strichfarbe-"));
            Assert.That(kreise[0].GetAttribute("fill"), Is.EqualTo("none"));
        });
    }

    /// **Die Zusicherung auf das Zahlenformat.** Sie faehrt unter genau der Kultur, unter
    /// der die Anwendung laeuft (Program.cs nagelt de-DE fest), und sichert zu, dass jede
    /// gebrochene Zahl im SVG einen PUNKT traegt. Mit `ToString()` statt
    /// `Diagrammrechnung.Zahl` staende hier "94,248 282,743" - ein ungueltiges
    /// `stroke-dasharray`, das den Ring im Betrieb zerstoert, waehrend jeder Test, der
    /// dieselbe falsche Zeichenkette erwartet, gruen bliebe.
    ///
    /// Geprueft werden ALLE gebrochenen Attribute des Rings: Radius, Bogenlaengen und
    /// Versatz. `viewBox`, `cx` und `cy` tragen ganze Zahlen und sind unempfindlich.
    [TestCase("de-DE")]
    [TestCase("fr-FR")]
    public void Jede_Zahl_im_SVG_traegt_einen_Punkt_kein_Komma(string kultur)
    {
        var vorher = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(kultur);
            var kreis = Gerendert(new("Männlich", 1), new("Weiblich", 3)).FindAll("circle")[1];

            Assert.Multiple(() =>
            {
                Assert.That(kreis.GetAttribute("r"), Is.EqualTo("60"));
                Assert.That(kreis.GetAttribute("stroke-dasharray"), Is.EqualTo("282.743 94.248"));
                Assert.That(kreis.GetAttribute("stroke-dashoffset"), Is.EqualTo("-94.248"));
                Assert.That(kreis.GetAttribute("stroke-dasharray"), Does.Not.Contain(","),
                    "ein Komma im stroke-dasharray macht das SVG ungueltig");
            });
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = vorher;
        }
    }

    [Test]
    public void Die_Summe_steht_in_der_Mitte() =>
        Assert.That(Gerendert(new("A", 1), new("B", 3)).Find("text").TextContent, Is.EqualTo("4"));

    [Test]
    public void Die_Legende_nennt_Anzahl_und_Prozent()
    {
        var cut = Gerendert(new("Männlich", 1), new("Weiblich", 3));

        var eintraege = cut.FindAll("li.fs-legende");
        Assert.Multiple(() =>
        {
            Assert.That(eintraege[0].TextContent, Does.Contain("Männlich").And.Contain("1 · 25 %"));
            Assert.That(eintraege[1].TextContent, Does.Contain("Weiblich").And.Contain("3 · 75 %"));
        });
    }

    [Test]
    public void Das_Diagramm_ist_fuer_ein_Vorleseprogramm_beschriftet() =>
        // Ohne die Auszeichnung waere der Ring ein leerer Kasten.
        Assert.That(Gerendert(new("Männlich", 1), new("Weiblich", 3)).Find("svg").GetAttribute("aria-label"),
            Is.EqualTo("Männlich: 25 Prozent, Weiblich: 75 Prozent"));

    [Test]
    public void Ohne_Daten_steht_ein_Satz_statt_eines_leeren_Kastens()
    {
        var cut = Gerendert();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Keine Daten vorhanden."));
            Assert.That(cut.FindAll("svg"), Is.Empty);
        });
    }

    [Test]
    public void Lauter_Nullen_zeichnen_nichts()
    {
        // Eine Verteilung, in der jede Kategorie 0 traegt, ist keine Verteilung.
        var cut = Gerendert(new("A", 0), new("B", 0));

        Assert.That(cut.Markup, Does.Contain("Keine Daten vorhanden."));
    }

    [Test]
    public void Die_Legende_benutzt_die_Fuellfamilie_nicht_die_Strichfamilie()
    {
        // Ein <span> hat kein `fill` - das Kaestchen braucht einen Hintergrund, und den
        // setzt in app.css nur `.fs-legende-farbe.fs-fuellfarbe-N`.
        var cut = Gerendert(new("Männlich", 1), new("Weiblich", 3));

        Assert.That(cut.Find("li.fs-legende span.fs-legende-farbe").GetAttribute("class"),
            Does.Contain("fs-fuellfarbe-0"));
    }

    [Test]
    public void Mehr_als_acht_Kategorien_beginnen_die_Farbfolge_von_vorn()
    {
        var cut = Render<Ring>(p => p.Add(x => x.Daten,
            [.. Enumerable.Range(1, 9).Select(i => new Balken($"K{i}", i))]));

        var kreise = cut.FindAll("circle");
        Assert.That(kreise[8].GetAttribute("class"), Is.EqualTo(kreise[0].GetAttribute("class")));
    }
}
