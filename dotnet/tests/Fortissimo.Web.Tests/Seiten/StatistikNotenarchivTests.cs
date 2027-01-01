using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Drei Kennzahlen, ein Ring und drei Balkenlisten. Die drei Listen sind feldgleich
/// (`VerteilungsEintrag`) und liessen sich im Markup vertauschen, ohne dass etwas auffiele -
/// deshalb tragen sie in der Fixture verschieden VIELE Eintraege, und jeder Test greift
/// ueber den `data-diagramm`-Haken seines Kastens zu.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class StatistikNotenarchivTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public NotenarchivStatistikDto Daten { get; set; } = Fixture();
        public bool Faellt { get; set; }

        /// Die Attrappe wertet den PFAD aus und wirft bei einem unerwarteten - sonst waere
        /// sie ein Sammelzweig, der jede Anfrage gleich beantwortet, und der Pfad in
        /// `ApiClient` haenge an nichts (Befund M-3, dort per Sabotage belegt).
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (!pfad.EndsWith("statistik/notenarchiv", StringComparison.Ordinal))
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

    /// Fixture-Regel, nachgerechnet: 87 Stuecke, davon 34 im Repertoire - die Differenz 53
    /// steht in keinem Feld, und keine der drei Zahlen ist 0 oder 1. Die drei Verteilungen
    /// haben drei, zwei und vier Eintraege; eine vertauschte Liste faellt damit schon an
    /// der Zeilenzahl auf. Die Reihenfolge im Record ist Genre, Vortragsart,
    /// Schwierigkeitsgrad - auf der Seite stehen sie anders, was genau der Grund fuer diese
    /// Vorsicht ist.
    private static NotenarchivStatistikDto Fixture(
        List<VerteilungsEintrag>? genres = null, int gesamt = 87, int repertoire = 34) =>
        new(gesamt, repertoire,
            genres ?? [new("Marsch", 21), new("Polka", 13), new("Choral", 6)],
            [new("Standkonzert", 17), new("Umzug", 9)],
            [new("leicht", 28), new("mittel", 19), new("schwer", 11), new("sehr schwer", 4)]);

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private static string Kachel(IRenderedComponent<StatistikNotenarchiv> cut, string beschriftung) =>
        cut.Find($"[data-kennzahl='{beschriftung}'] .fs-kennzahl-wert").TextContent.Trim();

    /// Beschriftung und Zahl je Legendenzeile, getrennt ausgelesen: `TextContent` der
    /// ganzen Zeile traegt den Zeilenumbruch des Markups mit.
    private static string[] Legende(AngleSharp.Dom.IElement kasten) =>
        [.. kasten.QuerySelectorAll("li.fs-legende").Select(l =>
            $"{l.QuerySelectorAll("span")[1].TextContent.Trim()} | {l.QuerySelector(".fs-balken-zahl")!.TextContent.Trim()}")];

    [Test]
    public void Die_drei_Kennzahlen_zeigen_Bestand_Repertoire_und_Genres()
    {
        var cut = Render<StatistikNotenarchiv>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Musikstücke"), Is.EqualTo("87"));
            Assert.That(Kachel(cut, "im Repertoire"), Is.EqualTo("34"));
            // Die Zahl der Genres ist die LAENGE der Verteilung, nicht eine ihrer Zahlen.
            Assert.That(Kachel(cut, "Genres"), Is.EqualTo("3"));
        });
    }

    /// SABOTAGE (Schritt 8, Nr. 5): in `NichtImRepertoire` das `-` durch ein `+` ersetzen -
    /// dann stuenden dort 121 statt 53. Es gibt kein Feld "nur im Archiv"; die Zahl ist
    /// gerechnet, und ohne diesen Test faellt eine falsche Rechnung nirgends auf.
    [Test]
    public void Der_Hinweis_nennt_die_Differenz_zum_Repertoire()
    {
        var cut = Render<StatistikNotenarchiv>();

        Assert.That(cut.Find("[data-kennzahl='im Repertoire']").TextContent, Does.Contain("53 im Archiv"));
    }

    [Test]
    public void Der_Ring_teilt_den_Bestand_in_Repertoire_und_Archiv()
    {
        var cut = Render<StatistikNotenarchiv>();

        var ring = cut.Find("[data-diagramm='Repertoire und Archiv']");
        Assert.Multiple(() =>
        {
            Assert.That(ring.QuerySelectorAll("circle"), Has.Count.EqualTo(2));
            // Die Prozentwerte stehen im KLARTEXT und deshalb mit deutschem Komma.
            Assert.That(Legende(ring),
                Is.EqualTo(new[] { "Im Repertoire | 34 · 39,1 %", "Nur im Archiv | 53 · 60,9 %" }));
            // Beide Teile zusammen sind der Gesamtbestand - deshalb steht er in der Mitte.
            Assert.That(ring.QuerySelector("text")!.TextContent, Is.EqualTo("87"));
        });
    }

    /// Die drei Listen sind feldgleich und stehen in einer anderen Reihenfolge als im
    /// Record. Jede wird deshalb einzeln festgenagelt - ueber ihren Kasten, nicht ueber den
    /// Seitentext.
    [Test]
    public void Die_drei_Balkenlisten_zeigen_jede_ihre_eigene_Verteilung()
    {
        var cut = Render<StatistikNotenarchiv>();

        string[] Zeilen(string haken) =>
            [.. cut.Find($"[data-diagramm='{haken}']").QuerySelectorAll(".fs-balken-bezeichnung")
                .Select(e => e.TextContent.Trim())];

        Assert.Multiple(() =>
        {
            Assert.That(Zeilen("Schwierigkeitsgrad"),
                Is.EqualTo(new[] { "leicht", "mittel", "schwer", "sehr schwer" }));
            Assert.That(Zeilen("Genre"), Is.EqualTo(new[] { "Marsch", "Polka", "Choral" }));
            Assert.That(Zeilen("Vortragsart"), Is.EqualTo(new[] { "Standkonzert", "Umzug" }));
            Assert.That(cut.Find("[data-diagramm='Genre']").QuerySelectorAll(".fs-balken-zahl")
                .Select(e => e.TextContent.Trim()), Is.EqualTo(new[] { "21", "13", "6" }));
        });
    }

    /// Ein leeres Genre-Feld ergibt einen Satz statt einer leeren Flaeche - und die beiden
    /// anderen Listen stehen weiter.
    [Test]
    public void Ohne_Genres_steht_ein_Satz_statt_einer_leeren_Flaeche()
    {
        handler.Daten = Fixture(genres: []);

        var cut = Render<StatistikNotenarchiv>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Genres"), Is.EqualTo("0"));
            Assert.That(cut.Find("[data-diagramm='Genre']").TextContent, Does.Contain("Keine Daten vorhanden."));
            Assert.That(cut.Find("[data-diagramm='Vortragsart']").QuerySelectorAll(".fs-balken-bezeichnung"),
                Has.Count.EqualTo(2));
        });
    }

    [Test]
    public void Faellt_die_Auswertung_aus_meldet_die_Seite_es()
    {
        handler.Faellt = true;

        var cut = Render<StatistikNotenarchiv>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[role=alert]"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("[data-kennzahl]"), Is.Empty);
            Assert.That(cut.FindAll("nav a[aria-current=page]").Single().TextContent.Trim(),
                Is.EqualTo("Notenarchiv"));
        });
    }
}
