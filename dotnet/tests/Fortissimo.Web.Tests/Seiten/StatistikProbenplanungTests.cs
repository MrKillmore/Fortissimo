using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Drei Bloecke mit drei verschiedenen Grundgesamtheiten (alle Einzelproben, nur aktive
/// Mitglieder, nur Ausbilder mit Probenreihe). Die Seite schreibt dazu bewusst nichts -
/// die Vorlage tut es auch nicht. Was die Tests halten, ist die Rechnung: Summen ueber
/// alle Reihen, der Ausfallanteil und die beiden Filter.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class StatistikProbenplanungTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public ProbenplanungStatistikDto Daten { get; set; } = Fixture();
        public bool Faellt { get; set; }

        /// Die Attrappe wertet den PFAD aus und wirft bei einem unerwarteten - wie
        /// `StatistikUebersichtTests.ApiHandler`. Ohne das war sie ein Sammelzweig: Sie
        /// beantwortete jede Anfrage mit demselben DTO, und `StatistikProbenplanung()` hing
        /// damit an keinem Pfad. Per Sabotage belegt (Befund M-3 der Modulpruefung): In
        /// `ApiClient` "statistik/probenplanung" durch "statistik/notenarchiv" ersetzt -
        /// alle 967 Tests blieben gruen. Mit dieser Klammer ist derselbe Griff rot.
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (!pfad.EndsWith("statistik/probenplanung", StringComparison.Ordinal))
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

    /// Fixture-Regel, nachgerechnet: Die beiden Reihen tragen 5 + 3 stattgefundene und
    /// 1 + 1 ausgefallene Proben - macht 8 und 2, zwei Zahlen, die in keiner einzelnen
    /// Reihe stehen, sodass die Summenprobe nicht zufaellig zutrifft. 2 von 10 sind
    /// 20 % - auch diese Zahl steht nirgends sonst. Die Einzelquoten (17 % und 25 %) sind
    /// verschieden und weder 0 noch 100. Ids sind 21, 37, 14, 23, 35 - nie 1, nie gleich.
    private static ProbenplanungStatistikDto Fixture(
        List<ProbenreiheStatistikEintrag>? reihen = null,
        List<MitgliedProbenQuoteEintrag>? anwesenheit = null,
        List<AusbilderVerguetungEintrag>? ausbilder = null) =>
        new(reihen ?? [
                new(21, "Hauptprobe", 5, 1, 0.167),
                new(37, "Jugendprobe", 3, 1, 0.25),
            ],
            anwesenheit ?? [
                new(14, "Bernd Ohlert", 21, "Hauptprobe", 5, 4, 0.8),
                new(23, "Carla Windt", 37, "Jugendprobe", 3, 2, 0.667),
                // Keine stattgefundene Probe - "0 von 0" ist keine Anwesenheitsquote.
                new(35, "Ohne Probe", 21, "Hauptprobe", 0, 0, null),
            ],
            ausbilder ?? [
                new(23, "Carla Windt", [new(2024, 9), new(2025, 14)]),
                new(35, "Doris Klemm", [new(2022, 6), new(2023, 11)]),
            ]);

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private static string Kachel(IRenderedComponent<StatistikProbenplanung> cut, string beschriftung) =>
        cut.Find($"[data-kennzahl='{beschriftung}'] .fs-kennzahl-wert").TextContent.Trim();

    [Test]
    public void Die_drei_Kennzahlen_zeigen_Proben_Ausfaelle_und_Reihen()
    {
        var cut = Render<StatistikProbenplanung>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Proben stattgefunden"), Is.EqualTo("8"));
            Assert.That(Kachel(cut, "ausgefallen"), Is.EqualTo("2"));
            Assert.That(Kachel(cut, "Probenreihen"), Is.EqualTo("2"));
        });
    }

    /// Die Summen laufen ueber ALLE Reihen - eine einzelne Reihe traegt weder 8 noch 2.
    [Test]
    public void Stattgefundene_und_ausgefallene_Proben_werden_ueber_alle_Reihen_summiert()
    {
        handler.Daten = Fixture(reihen: [
            new(21, "Hauptprobe", 7, 3, 0.3),
            new(37, "Jugendprobe", 4, 2, 0.333),
            new(48, "Registerprobe", 2, 1, 0.333),
        ]);

        var cut = Render<StatistikProbenplanung>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Proben stattgefunden"), Is.EqualTo("13"));
            Assert.That(Kachel(cut, "ausgefallen"), Is.EqualTo("6"));
            Assert.That(Kachel(cut, "Probenreihen"), Is.EqualTo("3"));
        });
    }

    /// 2 von 10 sind 20 %.
    [Test]
    public void Der_Ausfallhinweis_nennt_den_Anteil()
    {
        var cut = Render<StatistikProbenplanung>();

        Assert.That(cut.Find("[data-kennzahl='ausgefallen']").TextContent,
            Does.Contain("20% aller Termine"));
    }

    /// Abwesenheitszusicherung: Ein "0 % aller Termine" bei null Proben waere eine Zahl
    /// ohne Bezug. SABOTAGE: in `Ausfallhinweis` den Zweig `gesamt == 0` streichen - dann
    /// steht dort "0% aller Termine" (und ohne die Division-durch-null-Sperre NaN).
    [Test]
    public void Ohne_Proben_gibt_es_keinen_Ausfallhinweis()
    {
        handler.Daten = Fixture(reihen: []);

        var cut = Render<StatistikProbenplanung>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "ausgefallen"), Is.EqualTo("0"));
            Assert.That(cut.Find("[data-kennzahl='ausgefallen']").TextContent, Does.Not.Contain("aller Termine"));
        });
    }

    [Test]
    public void Die_Ausfallquote_steht_als_Prozentbalken_mit_Bezug_im_Label()
    {
        var cut = Render<StatistikProbenplanung>();

        var kasten = cut.Find("[data-diagramm='Ausfallquote je Reihe']");
        var labels = kasten.QuerySelectorAll(".fs-balken-bezeichnung").Select(e => e.TextContent.Trim()).ToList();
        var werte = kasten.QuerySelectorAll(".fs-balken-zahl").Select(e => e.TextContent.Trim()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(labels, Is.EqualTo(new[] { "Hauptprobe · 1 von 6", "Jugendprobe · 1 von 4" }));
            Assert.That(werte, Is.EqualTo(new[] { "17%", "25%" }));
            // Der Nachbarkasten zeigt die STUECKzahl, nicht die Quote - sonst waeren die
            // beiden vertauschbar.
            Assert.That(cut.Find("[data-diagramm='Stattgefundene Proben je Reihe']")
                .QuerySelectorAll(".fs-balken-zahl").Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[] { "5", "3" }));
        });
    }

    /// SABOTAGE: den Filter `Stattfindend > 0` streichen - dann stuende "Ohne Probe" mit
    /// 0 % da, obwohl es nie eine Probe gab.
    [Test]
    public void Wer_keine_stattgefundene_Probe_hatte_steht_nicht_in_der_Anwesenheit()
    {
        var cut = Render<StatistikProbenplanung>();

        var kasten = cut.Find("[data-diagramm='Anwesenheit je Mitglied']");

        Assert.Multiple(() =>
        {
            Assert.That(kasten.QuerySelectorAll(".fs-balken-bezeichnung"), Has.Count.EqualTo(2));
            Assert.That(kasten.TextContent, Does.Not.Contain("Ohne Probe"));
            Assert.That(kasten.TextContent, Does.Contain("Bernd Ohlert"));
        });
    }

    [Test]
    public void Das_Anwesenheitslabel_nennt_Name_Probenreihe_und_Bezug()
    {
        var cut = Render<StatistikProbenplanung>();

        var kasten = cut.Find("[data-diagramm='Anwesenheit je Mitglied']");
        var labels = kasten.QuerySelectorAll(".fs-balken-bezeichnung").Select(e => e.TextContent.Trim()).ToList();
        var werte = kasten.QuerySelectorAll(".fs-balken-zahl").Select(e => e.TextContent.Trim()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(labels, Is.EqualTo(new[]
            {
                "Bernd Ohlert · Hauptprobe · 4 von 5",
                "Carla Windt · Jugendprobe · 2 von 3",
            }));
            Assert.That(werte, Is.EqualTo(new[] { "80%", "67%" }));
        });
    }

    /// SABOTAGE (Schritt 8, Nr. 7): in den Ausbilderbalken `AnzahlAnwesend` durch `Jahr`
    /// ersetzen - `JahresAnwesendEintrag` heisst sein Zaehlfeld anders als
    /// `JahresAnzahlEintrag`, und vertauscht stuende hinter "2024" die Zahl 2024.
    [Test]
    public void Jeder_Ausbilder_bekommt_seinen_eigenen_Block()
    {
        var cut = Render<StatistikProbenplanung>();

        var kasten = cut.Find("[data-diagramm='Ausbilder: Anwesenheit je Jahr']");
        var bloecke = kasten.QuerySelectorAll(".d-flex.flex-column.gap-5 > div").ToList();

        Assert.Multiple(() =>
        {
            Assert.That(bloecke, Has.Count.EqualTo(2));
            Assert.That(bloecke[0].QuerySelector("h4")!.TextContent.Trim(), Is.EqualTo("Carla Windt"));
            Assert.That(bloecke[1].QuerySelector("h4")!.TextContent.Trim(), Is.EqualTo("Doris Klemm"));
            // Verschiedene Jahre je Block - und der Balken traegt die Anwesenheit, nicht
            // die Jahreszahl.
            Assert.That(bloecke[0].QuerySelectorAll(".fs-balken-bezeichnung").Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[] { "2024", "2025" }));
            Assert.That(bloecke[0].QuerySelectorAll(".fs-balken-zahl").Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[] { "9", "14" }));
            Assert.That(bloecke[1].QuerySelectorAll(".fs-balken-bezeichnung").Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[] { "2022", "2023" }));
            Assert.That(bloecke[1].QuerySelectorAll(".fs-balken-zahl").Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[] { "6", "11" }));
        });
    }

    /// Abwesenheitszusicherung. SABOTAGE (Schritt 8, Nr. 8): den Waechter
    /// `@if (d.AusbilderVerguetung.Count > 0)` streichen - dann steht ein leerer Kasten da.
    [Test]
    public void Ohne_Ausbilder_fehlt_der_Ausbilderblock()
    {
        handler.Daten = Fixture(ausbilder: []);

        var cut = Render<StatistikProbenplanung>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[data-diagramm='Ausbilder: Anwesenheit je Jahr']"), Is.Empty);
            // Die uebrigen drei Kaesten stehen weiter.
            Assert.That(cut.FindAll("[data-diagramm]"), Has.Count.EqualTo(3));
        });
    }

    [Test]
    public void Faellt_die_Auswertung_aus_meldet_die_Seite_es()
    {
        handler.Faellt = true;

        var cut = Render<StatistikProbenplanung>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[role=alert]"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("[data-kennzahl]"), Is.Empty);
            Assert.That(cut.FindAll("nav a"), Has.Count.EqualTo(7));
        });
    }
}
