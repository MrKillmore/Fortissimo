using Fortissimo.Web.Common;

namespace Fortissimo.Web.Tests.Common;

/// Gegenstueck zu components/diagramme/berechnung.test.ts. Die Grenzfaelle sind dort wie
/// hier der eigentliche Inhalt: Jeder von ihnen faengt eine Division durch null ab, die
/// sonst als NaN bis in eine Balkenbreite oder eine SVG-Koordinate durchschlaegt.
public class DiagrammrechnungTests
{
    [Test]
    public void Anteile_rechnen_auf_eine_Nachkommastelle() =>
        Assert.That(Diagrammrechnung.Anteile([1, 2]), Is.EqualTo(new[] { 33.3, 66.7 }));

    [Test]
    public void Anteile_liefern_bei_lauter_Nullen_keine_NaN() =>
        // Sonst schlaegt die Division bis in die Balkenbreite durch.
        Assert.That(Diagrammrechnung.Anteile([0, 0]), Is.EqualTo(new[] { 0.0, 0.0 }));

    [Test]
    public void Anteile_kommen_mit_einer_leeren_Liste_zurecht() =>
        Assert.That(Diagrammrechnung.Anteile([]), Is.Empty);

    [Test]
    public void Anteile_runden_den_Mittelpunkt_aufwaerts()
    {
        // .NETs Math.Round rundet vorgabeweise zur GERADEN Zahl, JavaScripts Math.round
        // aufwaerts (der 4c-Befund an `Geldbetrag`).
        //
        // **[1, 15], nicht [1, 7]**: Gerundet wird `w * 1000.0 / summe`. Bei 8 ergibt das
        // 125,0 - eine GANZE Zahl, und beide Rundungsmodi liefern 12,5; der Test waere in
        // beide Richtungen gruen gewesen und die Sabotage "AwayFromZero streichen" bliebe
        // wirkungslos. Bei 16 ergibt es 62,5, also einen echten Mittelpunkt.
        Assert.That(Diagrammrechnung.Anteile([1, 15])[0], Is.EqualTo(6.3));
    }

    [Test]
    public void Linienpunkte_verteilen_sich_gleichmaessig_ueber_die_Breite() =>
        Assert.That(Diagrammrechnung.LinienPunkte([1, 2, 3], 100, 50).Select(p => p.X),
            Is.EqualTo(new[] { 0.0, 50.0, 100.0 }));

    [Test]
    public void Der_groesste_Wert_steht_oben_und_der_kleinste_unten()
    {
        var punkte = Diagrammrechnung.LinienPunkte([1, 5], 100, 50, 0);

        Assert.Multiple(() =>
        {
            Assert.That(punkte[0].Y, Is.EqualTo(50.0));
            Assert.That(punkte[1].Y, Is.EqualTo(0.0));
        });
    }

    [Test]
    public void Lauter_gleiche_Werte_ergeben_eine_waagerechte_Linie() =>
        // Ohne diesen Fall waere es eine Division durch null.
        Assert.That(Diagrammrechnung.LinienPunkte([4, 4, 4], 100, 50).Select(p => p.Y),
            Is.EqualTo(new[] { 25.0, 25.0, 25.0 }));

    [Test]
    public void Ein_einzelner_Punkt_steht_in_der_Mitte() =>
        Assert.That(Diagrammrechnung.LinienPunkte([7], 100, 50), Is.EqualTo(new[] { (50.0, 25.0) }));

    [Test]
    public void Keine_Werte_ergeben_keine_Punkte() =>
        Assert.That(Diagrammrechnung.LinienPunkte([], 100, 50), Is.Empty);

    [Test]
    public void Ringsegmente_teilen_den_Umfang_im_Verhaeltnis_der_Werte()
    {
        var segmente = Diagrammrechnung.RingSegmente([1, 3], 400);

        Assert.Multiple(() =>
        {
            Assert.That(segmente[0].Laenge, Is.EqualTo(100.0));
            Assert.That(segmente[1].Laenge, Is.EqualTo(300.0));
            // Der zweite Versatz ist die Laenge des ersten Segments - nicht die halbe
            // Strecke. Der Vorlagentest prueft [1, 1] und bekommt -200; beide Faelle
            // stehen hier, weil eine Gleichverteilung die Reihenfolge nicht beweist.
            Assert.That(segmente[1].Versatz, Is.EqualTo(-100.0));
        });
    }

    [Test]
    public void Jedes_Ringsegment_steht_hinter_dem_vorherigen()
    {
        var segmente = Diagrammrechnung.RingSegmente([1, 1], 400);

        Assert.Multiple(() =>
        {
            Assert.That(segmente[0].Versatz, Is.EqualTo(0.0));
            Assert.That(segmente[1].Versatz, Is.EqualTo(-200.0));
        });
    }

    [Test]
    public void Lauter_Nullen_zeichnen_keinen_Ring() =>
        Assert.That(Diagrammrechnung.RingSegmente([0], 400)[0].Laenge, Is.EqualTo(0.0));

    /// Die schaerfere Fassung der Kulturprobe: Sie stellt die Kultur des Testfadens
    /// ausdruecklich auf de-DE - genau das, was Program.cs im Betrieb tut - und sichert
    /// zu, dass die SVG-Zahl trotzdem einen Punkt traegt. Damit braucht es keinen zweiten
    /// Testlauf unter fremder Kultur mehr, um den Fehler auszuschliessen: Ein
    /// `stroke-dasharray="94,248 282,743"` waere ungueltiges SVG, und **kein bUnit-Test
    /// saehe es**, wenn er dieselbe falsche Zeichenkette erwartete.
    [TestCase("de-DE")]
    [TestCase("en-US")]
    [TestCase("fr-FR")]
    public void Eine_SVG_Zahl_traegt_unter_jeder_Kultur_einen_Punkt(string kultur)
    {
        var vorher = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(kultur);
            Assert.Multiple(() =>
            {
                Assert.That(Diagrammrechnung.Zahl(66.66666), Is.EqualTo("66.667"));
                Assert.That(Diagrammrechnung.Zahl(94.2477796), Is.EqualTo("94.248"));
                // Die negative Null wird eingeebnet: .NET schriebe "-0", die Vorlage
                // schreibt "0" (JavaScript: String(-0) === "0"). Betrifft den ersten
                // Ringversatz, der sonst als stroke-dashoffset="-0" im Markup stuende (K-5).
                Assert.That(Diagrammrechnung.Zahl(-0.0), Is.EqualTo("0"));
                Assert.That(Diagrammrechnung.Zahl(1500.5), Is.EqualTo("1500.5"),
                    "auch kein Tausendertrennzeichen - das machte aus einer Koordinate zwei");
            });
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = vorher;
        }
    }

    [Test]
    public void Eine_Prozentzahl_im_Klartext_traegt_ein_Komma() =>
        Assert.That(Diagrammrechnung.Prozent(66.7), Is.EqualTo("66,7"));

    [Test]
    public void Eine_glatte_Prozentzahl_traegt_keine_Nachkommastelle() =>
        Assert.That(Diagrammrechnung.Prozent(50.0), Is.EqualTo("50"));
}
