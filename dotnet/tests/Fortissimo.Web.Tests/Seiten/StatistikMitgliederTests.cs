using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Sieben Diagrammkaesten aus einer einzigen Auswertung. Jeder Kasten traegt seine
/// Ueberschrift als `data-diagramm` an sich selbst - ohne den Haken koennte ein Test nur
/// pruefen, dass IRGENDWO eine Balkenzeile steht, und die Datenreihen liessen sich
/// rotieren, ohne dass ein einziger Test rot wuerde (Befund B2 der Nachpruefung von 4c).
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class StatistikMitgliederTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public MitgliederStatistikDto Daten { get; set; } = Fixture();
        public bool Faellt { get; set; }

        /// Die Attrappe wertet den PFAD aus und wirft bei einem unerwarteten - sonst waere
        /// sie ein Sammelzweig, der jede Anfrage gleich beantwortet, und der Pfad in
        /// `ApiClient` haenge an nichts (Befund M-3, dort per Sabotage belegt).
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (!pfad.EndsWith("statistik/mitglieder", StringComparison.Ordinal))
                throw new InvalidOperationException($"unerwarteter Pfad: {pfad}");

            if (Faellt)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
                {
                    Content = new StringContent("{\"message\":\"kaputt\"}", System.Text.Encoding.UTF8, "application/json"),
                });

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(Daten, options: JsonVertrag.Optionen),
            });
        }
    }

    /// Fixture-Regel: kein Feld traegt den Wert eines leeren Formulars. Jede Liste hat
    /// mindestens zwei Eintraege mit verschiedenen Zahlen; `Nettobestand`, `Eintritte` und
    /// `Austritte` tragen je Jahr DREI verschiedene Zahlen - sonst bewiese die Probe
    /// "der Verlauf zeigt den Nettobestand" nichts.
    private static MitgliederStatistikDto Fixture(
        double? zugehoerigkeit = 12.44,
        List<MitgliederEntwicklungEintrag>? entwicklung = null,
        List<VerteilungsEintrag>? jacken = null,
        List<VerteilungsEintrag>? hosen = null) =>
        new(47,
            [new("männlich", 30), new("weiblich", 17)],
            [new("30–39", 12), new("40–49", 9)],
            [new("aktiv", 41), new("passiv", 6)],
            [new("Trompete", 8), new("Klarinette", 5), new("Flöte", 3)],
            [new("Marsch", [new("Piccolo", 7), new("Lyra", 3)]),
             new("Konzert", [new("Marimba", 6), new("Lyra", 4)])],
            zugehoerigkeit,
            entwicklung ?? [new(2024, 4, 2, 45), new(2025, 6, 3, 48)],
            jacken ?? [new("52", 3), new("54", 5)],
            hosen ?? [new("48", 6), new("50", 3)]);

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private static string Kachel(IRenderedComponent<StatistikMitglieder> cut, string beschriftung) =>
        cut.Find($"[data-kennzahl='{beschriftung}'] .fs-kennzahl-wert").TextContent.Trim();

    [Test]
    public void Die_drei_Kennzahlen_zeigen_Bestand_Zugehoerigkeit_und_Register()
    {
        var cut = Render<StatistikMitglieder>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Mitglieder"), Is.EqualTo("47"));
            Assert.That(Kachel(cut, "Zugehörigkeit im Schnitt"), Is.EqualTo("12,4 J."));
            // Drei Register in der Fixture - die Zahl ist die Laenge der Verteilung.
            Assert.That(Kachel(cut, "belegte Register"), Is.EqualTo("3"));
        });
    }

    /// `null` heisst "kein Mitglied hat ein Eintrittsdatum", nicht "null Jahre".
    [Test]
    public void Ohne_Eintrittsdaten_steht_ein_Gedankenstrich()
    {
        handler.Daten = Fixture(zugehoerigkeit: null);

        Assert.That(Kachel(Render<StatistikMitglieder>(), "Zugehörigkeit im Schnitt"), Is.EqualTo("—"));
    }

    /// Feste Kultur statt der Umgebungskultur: Unter `LC_ALL=en_US.UTF-8` staende hier
    /// sonst "12.4 J." - dieselbe Fehlerklasse wie Befund B7 der Nachpruefung von 4c.
    /// Der Test stellt die Kultur selbst um, statt auf einen zweiten Testlauf zu warten.
    [TestCase("de-DE")]
    [TestCase("en-US")]
    public void Die_Zugehoerigkeit_traegt_unter_jeder_Kultur_ein_Komma(string kultur)
    {
        var vorher = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(kultur);
            Assert.That(Kachel(Render<StatistikMitglieder>(), "Zugehörigkeit im Schnitt"), Is.EqualTo("12,4 J."));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = vorher;
        }
    }

    [Test]
    public void Jedes_Diagramm_traegt_seine_Ueberschrift_am_eigenen_Kasten()
    {
        var cut = Render<StatistikMitglieder>();

        var kaesten = cut.FindAll("[data-diagramm]").Select(e => e.GetAttribute("data-diagramm")).ToList();
        Assert.That(kaesten, Is.EqualTo(new[]
        {
            "Entwicklung des Bestands", "Mitgliedsstatus", "Geschlecht",
            "Register und Stimmlage", "Altersstruktur",
            "Instrumente: Marsch", "Instrumente: Konzert",
            "Jackengrößen", "Hosengrößen",
        }));
    }

    /// Die drei Reihen der Entwicklung tragen je Jahr verschiedene Zahlen - der Verlauf
    /// muss den Nettobestand zeigen, nicht die Eintritte.
    ///
    /// SABOTAGE (Schritt 14, Nr. 8): in `StatistikMitglieder.razor` `Nettobestand(d)`
    /// durch `Eintritte(d)` ersetzen - dann steht "2024: 4, 2025: 6" da.
    [Test]
    public void Der_Verlauf_zeigt_den_Nettobestand_nicht_die_Eintritte()
    {
        var cut = Render<StatistikMitglieder>();

        var beschreibung = cut.FindComponent<Verlauf>().Find("svg").GetAttribute("aria-label");
        Assert.That(beschreibung, Is.EqualTo("2024: 45, 2025: 48"));
    }

    /// Eintritte und Austritte stehen nebeneinander und zeigen Gegenteiliges - ohne
    /// verschiedene Farben saehen sie gleich aus.
    [Test]
    public void Eintritte_und_Austritte_stehen_in_verschiedenen_Farben()
    {
        var cut = Render<StatistikMitglieder>();

        var kasten = cut.Find("[data-diagramm='Entwicklung des Bestands']");
        var fuellungen = kasten.QuerySelectorAll(".fs-balken-fuellung")
            .Select(e => e.GetAttribute("class")!).ToList();

        Assert.Multiple(() =>
        {
            // Zwei Jahre mal zwei Reihen.
            Assert.That(fuellungen, Has.Count.EqualTo(4));
            Assert.That(fuellungen[0], Does.Contain("fs-farbe-gut"));
            Assert.That(fuellungen[2], Does.Contain("fs-farbe-kritisch"));
            Assert.That(fuellungen[0], Is.Not.EqualTo(fuellungen[2]));
        });
    }

    /// Welche Zahlenreihe unter welcher Ueberschrift steht. Beide Balkenlisten stehen im
    /// SELBEN `data-diagramm`-Kasten ("Entwicklung des Bestands"); der Farbtest darueber
    /// liest nur Klassennamen und faengt ein Vertauschen deshalb nicht. Per Sabotage belegt
    /// (Befund M-4): `Eintritte(d)` und `Austritte(d)` an den beiden `BalkenListe`
    /// vertauscht - alle 967 Tests blieben gruen.
    ///
    /// Ueberschrift und Zahlen kommen aus DEMSELBEN Kaestchen, nicht aus zwei getrennten
    /// Abfragen: Damit haengt die Zusicherung an dem, was der Anwender nebeneinander sieht,
    /// und nicht an der Reihenfolge im Markup. Fixturewerte: Eintritte 4/6, Austritte 2/3.
    [Test]
    public void Unter_jeder_Ueberschrift_steht_ihre_eigene_Jahresreihe()
    {
        var cut = Render<StatistikMitglieder>();

        var kaestchen = cut.Find("[data-diagramm='Entwicklung des Bestands']")
            .QuerySelectorAll(".fs-diagrammgitter > div");
        var reihen = kaestchen.ToDictionary(
            k => k.QuerySelector("h4")!.TextContent.Trim(),
            k => string.Join(", ", k.QuerySelectorAll(".fs-balken-bezeichnung")
                .Zip(k.QuerySelectorAll(".fs-balken-zahl"),
                    (b, z) => $"{b.TextContent.Trim()}: {z.TextContent.Trim()}")));

        Assert.Multiple(() =>
        {
            Assert.That(reihen, Has.Count.EqualTo(2), "zwei Ueberschriften, zwei Reihen");
            Assert.That(reihen["Eintritte je Jahr"], Is.EqualTo("2024: 4, 2025: 6"));
            Assert.That(reihen["Austritte je Jahr"], Is.EqualTo("2024: 2, 2025: 3"));
        });
    }

    /// Abwesenheitszusicherung. SABOTAGE (Schritt 14, Nr. 10): den Waechter
    /// `@if (d.MitgliederEntwicklung.Count > 0)` streichen - dann steht der Kasten mit
    /// einem leeren Verlauf da.
    [Test]
    public void Ohne_Entwicklungsdaten_fehlt_der_Bestandskasten()
    {
        handler.Daten = Fixture(entwicklung: []);

        var cut = Render<StatistikMitglieder>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-diagramm='Entwicklung des Bestands']"), Is.Empty);
            Assert.That(cut.FindComponents<Verlauf>(), Is.Empty);
            // Die uebrigen Kaesten stehen weiter.
            Assert.That(cut.FindAll("[data-diagramm='Mitgliedsstatus']"), Has.Count.EqualTo(1));
        });
    }

    /// Abwesenheitszusicherung: Ohne eine einzige hinterlegte Groesse taugt eine
    /// Sammelbestellung nicht, und zwei leere Kaesten sagen nichts.
    [Test]
    public void Ohne_Groessenangaben_fehlen_die_beiden_Groessenkaesten()
    {
        handler.Daten = Fixture(jacken: [], hosen: []);

        var cut = Render<StatistikMitglieder>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-diagramm='Jackengrößen']"), Is.Empty);
            Assert.That(cut.FindAll("[data-diagramm='Hosengrößen']"), Is.Empty);
            // Die Gegenprobe zur Abwesenheitszusicherung: Es fehlen GENAU die beiden
            // Groessenkaesten, nicht der ganze untere Teil der Seite.
            Assert.That(cut.FindAll("[data-diagramm='Instrumente: Marsch']"), Has.Count.EqualTo(1));
        });
    }

    /// Mitglieder ohne hinterlegte Groesse fehlen im Diagramm - deshalb steht daneben,
    /// wie viele ueberhaupt eine Angabe haben.
    [Test]
    public void Die_Zahl_mit_Angabe_ist_die_Summe_der_Groessen()
    {
        var cut = Render<StatistikMitglieder>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-diagramm='Jackengrößen']").TextContent, Does.Contain("8 mit Angabe"));
            // Verschiedene Summen: Waeren beide 8, bliebe ein Vertauschen der beiden
            // Kaesten unbemerkt.
            Assert.That(cut.Find("[data-diagramm='Hosengrößen']").TextContent, Does.Contain("9 mit Angabe"));
        });
    }

    /// Anders als auf dem Ueberblick gibt es hier nur EINE Auswertung - faellt sie aus,
    /// gibt es nichts mehr zu zeigen, und das gehoert gemeldet.
    [Test]
    public void Faellt_die_Auswertung_aus_meldet_die_Seite_es()
    {
        handler.Faellt = true;

        var cut = Render<StatistikMitglieder>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[role=alert]"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("[data-kennzahl]"), Is.Empty);
            // Der Kopf bleibt stehen - der Bereichswechsel ist weiter moeglich.
            Assert.That(cut.FindAll("nav a"), Has.Count.EqualTo(7));
        });
    }
}
