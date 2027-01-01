using Bunit;
using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// Die Torte zeichnet Anteile an einem Ganzen als gefuellte Sektoren. Geprueft wird beides:
/// dass die Sektoren stimmen - und dass ihre Pfadangaben als gueltiges SVG dastehen. Das
/// zweite ist der schwerere Teil, weil eine falsch formatierte Zahl im Test genauso
/// aussieht wie im Betrieb, solange der Test dieselbe falsche Zeichenkette erwartet.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TorteTests : SeitenTestBasis
{
    private IRenderedComponent<Torte> Gerendert(params Balken[] daten) =>
        Render<Torte>(p => p.Add(x => x.Daten, daten));

    [Test]
    public void Jede_gefuellte_Kategorie_bekommt_ihren_Sektor()
    {
        var cut = Gerendert(new("Trommel", 3), new("Flöte", 7), new("Becken", 2));

        var sektoren = cut.FindAll("path");
        Assert.Multiple(() =>
        {
            Assert.That(sektoren, Has.Count.EqualTo(3));
            // Drei verschiedene Farben - sonst waere die Torte eine einfarbige Scheibe.
            Assert.That(sektoren.Select(s => s.GetAttribute("class")).Distinct().Count(), Is.EqualTo(3));
            // Die FUELLfamilie plus die Strichklasse: `fs-fuellfarbe-N` setzt nur `fill`,
            // `fs-tortensegment` nur `stroke`. Eine Klasse mit beidem machte beim Ring aus
            // dem Ring eine Scheibe (Befund S2-4) - die Trennung gilt auch hier.
            Assert.That(sektoren[0].GetAttribute("class"), Is.EqualTo("fs-fuellfarbe-0 fs-tortensegment"));
            Assert.That(cut.FindAll("circle"), Is.Empty);
        });
    }

    /// Ein Bogen von A nach A zeichnete NICHTS - bei einer einzigen Kategorie waere die
    /// Torte also leer, obwohl die Legende eine Farbe behauptet.
    [Test]
    public void Eine_einzige_Kategorie_ist_der_volle_Kreis()
    {
        var cut = Gerendert(new Balken("Flöte", 7));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("path"), Is.Empty);
            Assert.That(cut.FindAll("circle"), Has.Count.EqualTo(1));
            Assert.That(cut.Find("circle").GetAttribute("class"), Is.EqualTo("fs-fuellfarbe-0"));
            Assert.That(cut.Find("circle").GetAttribute("r"), Is.EqualTo("108"));
            Assert.That(cut.FindAll("li.fs-legende"), Has.Count.EqualTo(1));
        });
    }

    /// **Der Test, der die Torte vor der klassischen SVG-Falle schuetzt.** Ohne gesetztes
    /// `large-arc-flag` zeichnet SVG bei einem Sektor ueber 180 Grad den KURZEN Bogen - aus
    /// 70 % wuerden optisch 30 %, und kein anderer Test saehe es.
    [Test]
    public void Ein_Sektor_ueber_dem_Halbkreis_traegt_das_grosse_Bogenzeichen()
    {
        var cut = Gerendert(new("Viel", 7), new("Wenig", 3));

        var sektoren = cut.FindAll("path");
        Assert.Multiple(() =>
        {
            // 7 von 10 sind 252 Grad - mehr als ein Halbkreis.
            Assert.That(sektoren[0].GetAttribute("d"), Does.Contain("A 108 108 0 1 1 "));
            // 3 von 10 sind 108 Grad - weniger.
            Assert.That(sektoren[1].GetAttribute("d"), Does.Contain("A 108 108 0 0 1 "));
        });
    }

    /// SABOTAGE: den Filter `> 0` in `Gefuellt` streichen - dann stuende ein
    /// Legendeneintrag mit einer Farbe da, die im Diagramm nirgends vorkommt.
    [Test]
    public void Kategorien_mit_null_fallen_heraus()
    {
        var cut = Gerendert(new("Trommel", 3), new("Nie besetzt", 0), new("Flöte", 7));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("path"), Has.Count.EqualTo(2));
            Assert.That(cut.FindAll("li.fs-legende"), Has.Count.EqualTo(2));
            Assert.That(cut.Markup, Does.Not.Contain("Nie besetzt"));
        });
    }

    [Test]
    public void Die_Legende_nennt_Anzahl_und_Prozent()
    {
        var cut = Gerendert(new("Trommel", 3), new("Flöte", 7));

        var eintraege = cut.FindAll("li.fs-legende");
        Assert.Multiple(() =>
        {
            Assert.That(eintraege[0].TextContent, Does.Contain("Trommel").And.Contain("3 · 30 %"));
            Assert.That(eintraege[1].TextContent, Does.Contain("Flöte").And.Contain("7 · 70 %"));
            // Das Kaestchen braucht einen Hintergrund, und den setzt in app.css nur
            // `.fs-legende-farbe.fs-fuellfarbe-N`.
            Assert.That(cut.Find("li.fs-legende span.fs-legende-farbe").GetAttribute("class"),
                Does.Contain("fs-fuellfarbe-0"));
        });
    }

    [Test]
    public void Das_Diagramm_ist_fuer_ein_Vorleseprogramm_beschriftet() =>
        // Ohne die Auszeichnung waere die Torte ein leerer Kasten.
        Assert.That(Gerendert(new("Trommel", 3), new("Flöte", 7)).Find("svg").GetAttribute("aria-label"),
            Is.EqualTo("Trommel: 3 (30 Prozent), Flöte: 7 (70 Prozent)"));

    [Test]
    public void Ohne_Daten_steht_ein_Satz()
    {
        var ohne = Gerendert();
        // Lauter Nullen sind ebenfalls keine Verteilung.
        var nullen = Gerendert(new("A", 0), new("B", 0));

        Assert.Multiple(() =>
        {
            Assert.That(ohne.Markup, Does.Contain("Keine Daten vorhanden."));
            Assert.That(ohne.FindAll("svg"), Is.Empty);
            Assert.That(nullen.Markup, Does.Contain("Keine Daten vorhanden."));
            Assert.That(nullen.FindAll("svg"), Is.Empty);
        });
    }

    /// **Die Zusicherung auf das Zahlenformat**, wie beim Ring und beim Verlauf. Sie faehrt
    /// unter genau der Kultur, unter der die Anwendung laeuft (Program.cs nagelt de-DE
    /// fest), und sichert zu, dass jede gebrochene Zahl im Pfad einen PUNKT traegt.
    ///
    /// Im `d`-Attribut ist das keine Schoenheitsfrage: Das Komma trennt dort zwei
    /// Koordinaten. Aus "L 7,286 143,374" liest der Browser VIER Zahlen statt zwei - der
    /// Sektor verformt sich oder verschwindet, waehrend ein Test, der dieselbe falsche
    /// Zeichenkette erwartet, gruen bliebe. Deshalb die ganze Zeichenkette und zusaetzlich
    /// die Kommazaehlung: Sie bleibt auch dann scharf, wenn jemand spaeter eine Koordinate
    /// anhaengt.
    [TestCase("de-DE")]
    [TestCase("fr-FR")]
    public void Jede_Zahl_im_Pfad_traegt_einen_Punkt_kein_Komma(string kultur)
    {
        var vorher = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(kultur);
            var sektoren = Gerendert(new("Viel", 7), new("Wenig", 3)).FindAll("path");
            var pfade = sektoren.Select(s => s.GetAttribute("d")!).ToList();

            Assert.Multiple(() =>
            {
                Assert.That(pfade[0], Is.EqualTo("M 110 110 L 110 2 A 108 108 0 1 1 7.286 143.374 Z"));
                Assert.That(pfade[1], Is.EqualTo("M 110 110 L 7.286 143.374 A 108 108 0 0 1 110 2 Z"));
                Assert.That(pfade[0].Count(z => z == ','), Is.Zero,
                    "ein Komma im d-Attribut trennt zwei Koordinaten - aus zwei Zahlen wuerden vier");
                Assert.That(pfade[1].Count(z => z == ','), Is.Zero);
            });
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = vorher;
        }
    }

    [Test]
    public void Mehr_als_acht_Kategorien_beginnen_die_Farbfolge_von_vorn()
    {
        var cut = Render<Torte>(p => p.Add(x => x.Daten,
            [.. Enumerable.Range(1, 9).Select(i => new Balken($"K{i}", i))]));

        var sektoren = cut.FindAll("path");
        Assert.That(sektoren[8].GetAttribute("class"), Is.EqualTo(sektoren[0].GetAttribute("class")));
    }
}
