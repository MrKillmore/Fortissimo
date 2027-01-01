using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Die groesste der sieben Statistik-Seiten: vier Kennzahlen, fuenf Diagramme, eine Liste.
/// Jeder Diagrammkasten traegt seine Ueberschrift als `data-diagramm` an sich selbst -
/// ohne den Haken koennte ein Test nur pruefen, dass IRGENDWO eine Balkenzeile steht, und
/// zwei Reihen liessen sich vertauschen, ohne dass ein Test rot wuerde (Befund B2 der
/// Nachpruefung von 4c).
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class StatistikTermineTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public TerminStatistikDto Daten { get; set; } = Fixture();
        public bool Faellt { get; set; }

        /// Die Attrappe wertet den PFAD aus und wirft bei einem unerwarteten - sonst waere
        /// sie ein Sammelzweig, der jede Anfrage gleich beantwortet, und der Pfad in
        /// `ApiClient` haenge an nichts (Befund M-3, dort per Sabotage belegt).
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (!pfad.EndsWith("statistik/termine", StringComparison.Ordinal))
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

    /// Fixture-Regel: kein Feld traegt den Wert eines leeren Formulars, jede Liste hat
    /// mindestens zwei Eintraege, und keine zwei Zahlen sind gleich. Die Terminarten
    /// summieren sich auf 13 (4 + 7 + 2) - eine Zahl, die nirgends sonst steht, damit die
    /// Summenprobe nicht zufaellig zutrifft. Die drei Besetzungseintraege tragen Ids 31,
    /// 47 und 58 (nie 1, nie gleich), und genau EINER ist unterbesetzt.
    private static TerminStatistikDto Fixture(
        List<JahresAnzahlEintrag>? entwicklung = null,
        List<BesetzungsgradEintrag>? besetzung = null,
        List<JahresAnzahlEintrag>? neuanfragen = null) =>
        new([new("Umzug", 4), new("Konzert", 7), new("Ständchen", 2)],
            new(9, 4),
            entwicklung ?? [new(2023, 5), new(2024, 9), new(2025, 6)],
            123456,
            [new("Umzug", 123456), new("Konzert", 98765)],
            besetzung ?? [
                new(31, "Schützenfest Vegesack", new DateTime(2025, 6, 14, 0, 0, 0, DateTimeKind.Utc),
                    [new(12, "Marschtrommel", 2, 4, 4, true)], true),
                new(47, "Laternenumzug Grohn", new DateTime(2025, 11, 8, 0, 0, 0, DateTimeKind.Utc),
                    [new(18, "Piccoloflöte", 1, 6, 3, false)], false),
                new(58, "Neujahrsempfang", new DateTime(2026, 1, 11, 0, 0, 0, DateTimeKind.Utc),
                    [new(12, "Marschtrommel", 3, 2, 2, true)], true),
            ],
            new(new(6, 17), neuanfragen ?? [new(2024, 3), new(2025, 8)]));

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private static string Kachel(IRenderedComponent<StatistikTermine> cut, string beschriftung) =>
        cut.Find($"[data-kennzahl='{beschriftung}'] .fs-kennzahl-wert").TextContent.Trim();

    private static string Hinweis(IRenderedComponent<StatistikTermine> cut, string beschriftung) =>
        cut.Find($"[data-kennzahl='{beschriftung}']").TextContent;

    [Test]
    public void Die_vier_Kennzahlen_zeigen_Termine_Einnahmen_Kunden_und_Unterbesetzung()
    {
        var cut = Render<StatistikTermine>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Durchgeführte Termine"), Is.EqualTo("13"));
            Assert.That(Kachel(cut, "Einnahmen"), Is.EqualTo("1.234,56 €"));
            Assert.That(Kachel(cut, "Kunden"), Is.EqualTo("17"));
            Assert.That(Kachel(cut, "unterbesetzte Termine"), Is.EqualTo("1"));
        });
    }

    /// Es gibt keinen Endpunkt "Anzahl Termine" - die Summe der Terminarten ist sie.
    /// 4 + 7 + 2 = 13; keine einzelne Terminart traegt diese Zahl.
    [Test]
    public void Die_Terminzahl_ist_die_Summe_der_Terminarten()
    {
        var cut = Render<StatistikTermine>();

        Assert.That(Kachel(cut, "Durchgeführte Termine"), Is.EqualTo("13"));
    }

    /// Cent sind keine Euro: 123456 sind 1.234,56 €, nicht 123456 €.
    [Test]
    public void Die_Einnahmen_stehen_in_Euro()
    {
        var cut = Render<StatistikTermine>();

        Assert.That(Kachel(cut, "Einnahmen"), Is.EqualTo("1.234,56 €"));
    }

    [Test]
    public void Der_Kundenhinweis_nennt_die_Erstanfragen()
    {
        var cut = Render<StatistikTermine>();

        Assert.That(Hinweis(cut, "Kunden"), Does.Contain("6 Erstanfragen"));
    }

    /// SABOTAGE (Schritt 8, Nr. 3): in `Unterbesetzt` das `!` streichen - dann stuenden
    /// dort 2 statt 1.
    [Test]
    public void Unterbesetzte_Termine_werden_gezaehlt_nicht_alle()
    {
        var cut = Render<StatistikTermine>();

        Assert.Multiple(() =>
        {
            // Drei Eintraege, einer unterbesetzt.
            Assert.That(Kachel(cut, "unterbesetzte Termine"), Is.EqualTo("1"));
            Assert.That(Hinweis(cut, "unterbesetzte Termine"), Does.Contain("Mindestbesetzung nicht erreicht"));
        });
    }

    [Test]
    public void Sind_alle_besetzt_sagt_der_Hinweis_das()
    {
        handler.Daten = Fixture(besetzung: [
            new(31, "Schützenfest Vegesack", new DateTime(2025, 6, 14, 0, 0, 0, DateTimeKind.Utc),
                [new(12, "Marschtrommel", 2, 4, 4, true)], true),
            new(47, "Laternenumzug Grohn", new DateTime(2025, 11, 8, 0, 0, 0, DateTimeKind.Utc),
                [new(18, "Piccoloflöte", 1, 6, 6, true)], true),
        ]);

        var cut = Render<StatistikTermine>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "unterbesetzte Termine"), Is.EqualTo("0"));
            Assert.That(Hinweis(cut, "unterbesetzte Termine"), Does.Contain("alle Mindestbesetzungen erfüllt"));
            Assert.That(Hinweis(cut, "unterbesetzte Termine"), Does.Not.Contain("nicht erreicht"));
        });
    }

    /// Der Balken traegt den CENT-Betrag (damit die Laengen stimmen), das Label den
    /// lesbaren Euro-Betrag.
    ///
    /// SABOTAGE (Schritt 8, Nr. 2): `e.SummeCent` im Balken durch `e.SummeCent / 100`
    /// ersetzen - dann steht dort `aria-valuenow="1234"`.
    [Test]
    public void Die_Einnahmen_je_Terminart_tragen_den_Betrag_im_Label()
    {
        var cut = Render<StatistikTermine>();

        var kasten = cut.Find("[data-diagramm='Einnahmen je Terminart']");
        var labels = kasten.QuerySelectorAll(".fs-balken-bezeichnung").Select(e => e.TextContent.Trim()).ToList();
        var werte = kasten.QuerySelectorAll("[role=meter]").Select(e => e.GetAttribute("aria-valuenow")).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(labels, Is.EqualTo(new[] { "Umzug · 1.234,56 €", "Konzert · 987,65 €" }));
            Assert.That(werte, Is.EqualTo(new[] { "123456", "98765" }));
        });
    }

    [Test]
    public void Die_Sichtbarkeit_ist_ein_Ring_mit_zwei_Segmenten()
    {
        var cut = Render<StatistikTermine>();

        var kasten = cut.Find("[data-diagramm='Sichtbarkeit']");

        Assert.Multiple(() =>
        {
            // Zwei Kategorien, zwei Ringsegmente - und zwei verschiedene Farbklassen.
            var segmente = kasten.QuerySelectorAll("circle").Select(e => e.GetAttribute("class")!).ToList();
            Assert.That(segmente, Has.Count.EqualTo(2));
            Assert.That(segmente[0], Is.Not.EqualTo(segmente[1]));
            // Die Zahlen stehen im Klartext daneben - Zustand nie allein ueber Farbe.
            Assert.That(kasten.TextContent, Does.Contain("Öffentlich"));
            Assert.That(kasten.TextContent, Does.Contain("Intern"));
            // Der Ring beschreibt sich in ANTEILEN, nicht in Stueckzahlen: 9 von 13 sind
            // 69,2 %, 4 von 13 sind 30,8 %. Die Stueckzahl steht daneben in der Legende.
            Assert.That(kasten.QuerySelector("svg")!.GetAttribute("aria-label"),
                Is.EqualTo("Öffentlich: 69,2 Prozent, Intern: 30,8 Prozent"));
            Assert.That(kasten.QuerySelectorAll("li.fs-legende .fs-balken-zahl")
                .Select(e => e.TextContent.Replace("\n", " ").Trim()).First(),
                Does.StartWith("9 ·"));
        });
    }

    [Test]
    public void Die_Besetzungsliste_nennt_den_Zustand_im_Klartext()
    {
        var cut = Render<StatistikTermine>();

        var zeilen = cut.FindAll("li.fs-besetzungsstand").Select(e => e.TextContent).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(zeilen, Has.Count.EqualTo(3));
            Assert.That(zeilen[0], Does.Contain("Schützenfest Vegesack"));
            Assert.That(zeilen[0], Does.Contain("vollständig besetzt"));
            Assert.That(zeilen[1], Does.Contain("Laternenumzug Grohn"));
            Assert.That(zeilen[1], Does.Contain("unterbesetzt"));
            // Kein "vollständig besetzt" in der unterbesetzten Zeile - der Klartext ist
            // die Aussage, nicht nur die Farbe daneben.
            Assert.That(zeilen[1], Does.Not.Contain("vollständig"));
        });
    }

    /// Abwesenheitszusicherung. SABOTAGE: den Waechter
    /// `@if (d.TerminEntwicklungJeJahr.Count > 0)` streichen - dann steht der Kasten mit
    /// einem leeren Verlauf da.
    [Test]
    public void Ohne_Entwicklungsdaten_fehlt_der_Verlauf()
    {
        handler.Daten = Fixture(entwicklung: []);

        var cut = Render<StatistikTermine>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-diagramm='Termine je Jahr']"), Is.Empty);
            // Der zweite Verlauf (Neuanfragen) steht weiter - es fehlt genau einer.
            Assert.That(cut.FindComponents<Verlauf>(), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("[data-diagramm='Neuanfragen je Jahr']"), Has.Count.EqualTo(1));
        });
    }

    /// Beide Verlaeufe haben dieselbe Form - vertauscht saehe man es nicht, deshalb je eine
    /// eigene Zusicherung auf die Reihe im `aria-label`.
    [Test]
    public void Die_beiden_Verlaeufe_zeigen_verschiedene_Reihen()
    {
        var cut = Render<StatistikTermine>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("[data-diagramm='Termine je Jahr'] svg").GetAttribute("aria-label"),
                Is.EqualTo("2023: 5, 2024: 9, 2025: 6"));
            Assert.That(cut.Find("[data-diagramm='Neuanfragen je Jahr'] svg").GetAttribute("aria-label"),
                Is.EqualTo("2024: 3, 2025: 8"));
        });
    }

    /// Die einzige neue PFADANGABE dieser Aufgabe: Der Verlauf der Termine je Jahr rechnet
    /// aus 5/9/6 eine gebrochene Koordinate (95,5 px auf 122 px Nutzhoehe). Die Anwendung
    /// laeuft auf de-DE (Program.cs), und dort schriebe `ToString()` ein Komma - im
    /// `points`-Attribut trennt das Komma aber X von Y, aus DREI Punkten wuerden also FUENF
    /// und das SVG zeichnete Unsinn statt gar nichts. Deshalb nicht nur die Zeichenkette,
    /// sondern auch die Zahl der Kommata.
    ///
    /// Der Test stellt die Kultur des Testfadens selbst um, statt auf einen zweiten
    /// Testlauf unter `LC_ALL` zu warten.
    [TestCase("de-DE")]
    [TestCase("fr-FR")]
    public void Die_Pfadangabe_des_Terminverlaufs_traegt_Punkte_als_Dezimaltrennzeichen(string kultur)
    {
        var vorher = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(kultur);
            var cut = Render<StatistikTermine>();

            var linie = cut.Find("[data-diagramm='Termine je Jahr'] polyline").GetAttribute("points")!;
            var flaeche = cut.Find("[data-diagramm='Termine je Jahr'] polygon").GetAttribute("points")!;

            Assert.Multiple(() =>
            {
                Assert.That(linie, Is.EqualTo("0,126 300,4 600,95.5"));
                // Drei Punkte, drei Kommata. Mit `ToString()` waeren es vier.
                Assert.That(linie.Count(c => c == ','), Is.EqualTo(3));
                Assert.That(flaeche, Does.Contain("95.5"));
                Assert.That(flaeche.Count(c => c == ','), Is.EqualTo(5));
            });
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = vorher;
        }
    }

    /// Abwesenheitszusicherung: Die `Zeilen` eines Besetzungseintrags (Instrumententyp,
    /// Stimme, benoetigt, zugesagt) zeigt die Vorlage NICHT - nur das Gesamturteil. Eine
    /// benannte Auslassung, kein Versehen.
    ///
    /// SABOTAGE (Schritt 8, Nr. 9): die `Zeilen` zusaetzlich rendern - dann stehen
    /// "Marschtrommel" und "Piccoloflöte" auf der Seite.
    [Test]
    public void Die_Besetzungszeilen_im_Detail_werden_NICHT_gezeigt()
    {
        var cut = Render<StatistikTermine>();

        Assert.Multiple(() =>
        {
            // Die Fixture traegt die Zeilen - sie duerfen nur nicht auf dem Schirm landen.
            Assert.That(handler.Daten.Besetzungsgrad[0].Zeilen, Is.Not.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("Marschtrommel"));
            Assert.That(cut.Markup, Does.Not.Contain("Piccoloflöte"));
        });
    }

    /// Es gibt hier nur EINE Auswertung - faellt sie aus, gibt es nichts mehr zu zeigen,
    /// und das gehoert gemeldet.
    [Test]
    public void Faellt_die_Auswertung_aus_meldet_die_Seite_es()
    {
        handler.Faellt = true;

        var cut = Render<StatistikTermine>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[role=alert]"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("[data-kennzahl]"), Is.Empty);
            // Der Kopf bleibt stehen - der Bereichswechsel ist weiter moeglich.
            Assert.That(cut.FindAll("nav a"), Has.Count.EqualTo(7));
        });
    }
}
