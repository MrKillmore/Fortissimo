using Bunit;
using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// Der Balken ist kein Bild, sondern eine Verhaeltnisangabe - und die muss auch ohne Farbe
/// lesbar sein (globale Vorgabe: "Zustand nicht allein ueber Farbe"). Deshalb steht die Zahl
/// neben jedem Balken, und der Balken selbst traegt die ARIA-Auszeichnung eines Messwerts.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class BalkenListeTests : SeitenTestBasis
{
    private IRenderedComponent<BalkenListe> Gerendert(IReadOnlyList<Balken> daten, string einheit = "") =>
        Render<BalkenListe>(p => p.Add(b => b.Daten, daten).Add(b => b.Einheit, einheit));

    /// Der laengste Balken ist die volle Breite, alle anderen ihr Anteil daran - je Liste
    /// eigens skaliert, nicht gegen ein globales Maximum (siehe CLAUDE.md, Diagrammregel).
    [Test]
    public void Der_groesste_Wert_fuellt_die_Breite_und_der_Rest_ist_sein_Anteil()
    {
        var cut = Gerendert([new("2024", 4), new("2025", 8), new("2026", 2)]);

        var breiten = cut.FindAll("div.fs-balken-fuellung").Select(e => e.GetAttribute("style")!).ToList();
        Assert.That(breiten[0], Does.Contain("width:50%"));
        Assert.That(breiten[1], Does.Contain("width:100%"));
        Assert.That(breiten[2], Does.Contain("width:25%"));
    }

    /// Der halbe Prozentpunkt wird AUFgerundet, nicht zur geraden Zahl - wie `Math.round`
    /// in der Vorlage und wie jede andere Rundung der Anwendung. 1 von 8 sind 12,5 %
    /// (aufgerundet 13, zur geraden Zahl 12), 5 von 8 sind 62,5 % (63 gegen 62).
    ///
    /// SABOTAGE: `MidpointRounding.AwayFromZero` in `BalkenListe.Anteil` streichen - dann
    /// stehen hier 12 % und 62 %. Die uebrigen Tests der Klasse merken nichts, weil ihre
    /// Werte (50/100/25 %) keinen Mittelpunkt treffen (Befund K-1).
    [Test]
    public void Ein_halber_Prozentpunkt_wird_aufgerundet()
    {
        var cut = Gerendert([new("2024", 1), new("2025", 8), new("2026", 5)]);

        var breiten = cut.FindAll("div.fs-balken-fuellung").Select(e => e.GetAttribute("style")!).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(breiten[0], Does.Contain("width:13%"));
            Assert.That(breiten[1], Does.Contain("width:100%"));
            Assert.That(breiten[2], Does.Contain("width:63%"));
        });
    }

    /// Ein Datensatz mit lauter Nullen darf nicht durch Null teilen.
    ///
    /// SABOTAGE, gegen die die alte Fassung gruen blieb: in `BalkenListe.razor` die Fuellung
    /// nur noch bei einem Anteil > 0 rendern (`@if (Anteil(punkt) > 0) { … }`). Dann findet
    /// der Selektor NICHTS - und `Is.All` ist ueber einer leeren Menge wahr. Die uebrigen
    /// vier Tests der Klasse merkten nichts, weil ihre Daten alle > 0 sind. Die
    /// Zaehlzusicherung davor ist der ganze Unterschied: Erst sie sagt, dass ueberhaupt
    /// zwei Fuellungen da sind, deren Breite man pruefen kann.
    [Test]
    public void Lauter_Nullen_ergeben_leere_Balken_statt_einer_Ausnahme()
    {
        var cut = Gerendert([new("2024", 0), new("2025", 0)]);

        var fuellungen = cut.FindAll("div.fs-balken-fuellung");
        Assert.That(fuellungen, Has.Count.EqualTo(2), "es muessen zwei Fuellungen da sein");
        Assert.That(fuellungen.Select(e => e.GetAttribute("style")!), Is.All.Contain("width:0%"));
    }

    /// Zwei Datenpunkte, und jede Zahl an IHRER Zeile: Mit einem einzigen Balken und
    /// `cut.Markup, Does.Contain(...)` sagte der Test nicht, ob "8 €" beim Jahr 2025 steht -
    /// ein vertauschtes Label/Wert-Paar oder ein an die falsche Zeile gehaengter Wert blieb
    /// unbemerkt. Dieselbe Schwaeche wie S2-7; im selben Durchgang mitgezogen.
    [Test]
    public void Jeder_Balken_traegt_seine_Zahl_im_Klartext()
    {
        var cut = Gerendert([new("2025", 8), new("2026", 3)], " €");

        var zeilen = cut.FindAll("div.fs-balkenzeile");
        Assert.That(zeilen, Has.Count.EqualTo(2));
        string Text(int i, string klasse) => zeilen[i].QuerySelector($"p.{klasse}")!.TextContent.Trim();
        Assert.Multiple(() =>
        {
            Assert.That(Text(0, "fs-balken-bezeichnung"), Is.EqualTo("2025"));
            Assert.That(Text(0, "fs-balken-zahl"), Is.EqualTo("8 €"));
            Assert.That(Text(1, "fs-balken-bezeichnung"), Is.EqualTo("2026"));
            Assert.That(Text(1, "fs-balken-zahl"), Is.EqualTo("3 €"));
        });
    }

    /// Ein Balken ohne vorlesbaren Wert waere fuer ein Vorleseprogramm ein leeres Kaestchen.
    [Test]
    public void Der_Balken_ist_als_Messwert_ausgezeichnet()
    {
        var cut = Gerendert([new("2025", 8), new("2026", 2)]);

        var erster = cut.FindAll("div[role=meter]")[0];
        Assert.That(erster.GetAttribute("aria-valuenow"), Is.EqualTo("8"));
        Assert.That(erster.GetAttribute("aria-valuemax"), Is.EqualTo("8"));
        Assert.That(erster.GetAttribute("aria-label"), Is.EqualTo("2025"));
    }

    /// Ohne Farbklasse bleibt alles wie vor 4e - der Parameter kommt leer hinzu und
    /// aendert an keinem der 19 bestehenden Nutzer etwas.
    [Test]
    public void Ohne_Farbklasse_traegt_die_Fuellung_nur_die_Grundklasse()
    {
        var cut = Gerendert([new("A", 3)]);

        Assert.That(cut.Find(".fs-balken-fuellung").GetAttribute("class")!.Trim(),
            Is.EqualTo("fs-balken-fuellung"));
    }

    /// Zwei Reihen nebeneinander, die Gegenteiliges zeigen (Eintritte gegen Austritte),
    /// saehen ohne den Parameter gleich aus.
    [Test]
    public void Eine_Farbklasse_kommt_zur_Fuellung_hinzu()
    {
        var cut = Render<BalkenListe>(p => p
            .Add(x => x.Daten, new List<Balken> { new("A", 3) })
            .Add(x => x.Farbklasse, "fs-farbe-kritisch"));

        var klassen = cut.Find(".fs-balken-fuellung").GetAttribute("class")!;
        Assert.Multiple(() =>
        {
            // BEIDE - die Farbklasse ersetzt die Grundklasse nicht, sie ueberschreibt sie.
            Assert.That(klassen, Does.Contain("fs-balken-fuellung"));
            Assert.That(klassen, Does.Contain("fs-farbe-kritisch"));
        });
    }

    /// Der Hinweis steht da - und zwar ANSTELLE der Balken, nicht zusaetzlich zu ihnen.
    /// Ohne die zweite Zeile waere auch eine Fassung gruen, die den Satz ueber eine leere
    /// Balkenliste schreibt.
    [Test]
    public void Ohne_Daten_steht_ein_Hinweis_statt_einer_leeren_Flaeche()
    {
        var cut = Gerendert([]);

        Assert.That(cut.FindAll("div.fs-balken"), Is.Empty);
        Assert.That(cut.Markup, Does.Contain("Keine Daten vorhanden."));
        Assert.That(cut.FindAll("div.fs-balken-fuellung"), Is.Empty);
    }
}
