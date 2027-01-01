using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Vier Kennzahlen, ein Ring und zwei Balkenlisten. Die beiden Balkenlisten zeigen
/// dieselben Arten mit VERSCHIEDENEN Zahlen (Stueckzahl und Anschaffungswert) - deshalb
/// pruefen die Tests je Kasten ueber seinen `data-diagramm`-Haken, nicht ueber den ganzen
/// Seitentext: Vertauscht saehe man es sonst nicht.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class StatistikAusruestungTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public AusruestungsStatistikDto Daten { get; set; } = Fixture();
        public bool Faellt { get; set; }

        /// Die Attrappe wertet den PFAD aus und wirft bei einem unerwarteten - sonst waere
        /// sie ein Sammelzweig, der jede Anfrage gleich beantwortet, und der Pfad in
        /// `ApiClient` haenge an nichts (Befund M-3, dort per Sabotage belegt).
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (!pfad.EndsWith("statistik/ausruestung", StringComparison.Ordinal))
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

    /// Fixture-Regel, nachgerechnet: Keine Zahl ist 0 oder 1, und keine zwei sind gleich -
    /// Gesamtanzahl 34, im Lager 12, ausgegeben 19, ausgemustert 3. Ein Vertauschen von
    /// `ImLager` und `Ausgegeben` (im Record stehen sie in dieser Reihenfolge, auf der Seite
    /// umgekehrt) faellt damit auf. Die drei Stueckzahlen der Arten (14, 11, 9) sind von
    /// allen anderen verschieden, und die drei Werte in Cent ergeben NICHT die
    /// Gesamtsumme - die kommt eigens vom Server, und eine Seite, die sie nachrechnete,
    /// waere rot.
    private static AusruestungsStatistikDto Fixture(List<AusruestungsTypWert>? jeTyp = null) =>
        new(34, 12, 19, 3, 1234550,
            jeTyp ?? [
                new("Uniformjacke", 14, 728000),
                new("Hose", 11, 341000),
                new("Mütze", 9, 96500),
            ]);

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private static string Kachel(IRenderedComponent<StatistikAusruestung> cut, string beschriftung) =>
        cut.Find($"[data-kennzahl='{beschriftung}'] .fs-kennzahl-wert").TextContent.Trim();

    /// Beschriftung und Zahl je Legendenzeile, getrennt ausgelesen: `TextContent` der
    /// ganzen Zeile traegt den Zeilenumbruch des Markups mit und machte den Vergleich
    /// unlesbar.
    private static string[] Legende(AngleSharp.Dom.IElement kasten) =>
        [.. kasten.QuerySelectorAll("li.fs-legende").Select(l =>
            $"{l.QuerySelectorAll("span")[1].TextContent.Trim()} | {l.QuerySelector(".fs-balken-zahl")!.TextContent.Trim()}")];

    [Test]
    public void Die_vier_Kennzahlen_zeigen_Bestand_Verbleib_und_Wert()
    {
        var cut = Render<StatistikAusruestung>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Gegenstände"), Is.EqualTo("34"));
            Assert.That(Kachel(cut, "ausgegeben"), Is.EqualTo("19"));
            Assert.That(Kachel(cut, "im Lager"), Is.EqualTo("12"));
            // Cent kommen als Eurobetrag heraus, deutsch geschrieben und mit Zeichen.
            Assert.That(Kachel(cut, "Anschaffungswert"), Is.EqualTo("12.345,50 €"));
        });
    }

    /// Der Ring zeigt alle DREI Verbleibsorte - ohne den ausgemusterten Rest ergaenzten
    /// sich die Anteile nicht zum Bestand.
    [Test]
    public void Der_Ring_zeigt_die_drei_Verbleibsorte()
    {
        var cut = Render<StatistikAusruestung>();

        var ring = cut.Find("[data-diagramm='Wo die Ausrüstung ist']");
        Assert.Multiple(() =>
        {
            Assert.That(ring.QuerySelectorAll("circle"), Has.Count.EqualTo(3));
            Assert.That(Legende(ring), Is.EqualTo(new[]
            {
                "Ausgegeben | 19 · 55,9 %",
                "Im Lager | 12 · 35,3 %",
                "Ausgemustert | 3 · 8,8 %",
            }));
            // Die Summe in der Mitte des Rings ist die der drei Orte (34) - hier zufaellig
            // die Gesamtanzahl, aber gerechnet, nicht abgeschrieben.
            Assert.That(ring.QuerySelector("text")!.TextContent, Is.EqualTo("34"));
        });
    }

    /// SABOTAGE (Schritt 8, Nr. 4): in `JeTyp` `t.Typ` durch `t.Anzahl.ToString()` ersetzen.
    /// `AusruestungsTypWert` heisst sein Textfeld `Typ`, nicht `Label` - wer die Zeile von
    /// einer Nachbarseite abschreibt, uebersetzt nicht einmal.
    [Test]
    public void Je_Art_zeigt_den_Typnamen_und_die_Stueckzahl()
    {
        var cut = Render<StatistikAusruestung>();

        var kasten = cut.Find("[data-diagramm='Je Art']");
        Assert.Multiple(() =>
        {
            Assert.That(kasten.QuerySelectorAll(".fs-balken-bezeichnung").Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[] { "Uniformjacke", "Hose", "Mütze" }));
            Assert.That(kasten.QuerySelectorAll(".fs-balken-zahl").Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[] { "14", "11", "9" }));
        });
    }

    /// Der Balken traegt den CENTwert (die Laenge ist ein Verhaeltnis), das Label den
    /// lesbaren Eurobetrag. Vertauscht waere die laengste Zeile die teuerste Art - was
    /// zufaellig stimmen kann und deshalb einzeln festgehalten wird.
    [Test]
    public void Der_Anschaffungswert_traegt_den_Eurobetrag_im_Label_und_den_Centwert_im_Balken()
    {
        var cut = Render<StatistikAusruestung>();

        var kasten = cut.Find("[data-diagramm='Anschaffungswert je Art']");
        Assert.Multiple(() =>
        {
            Assert.That(kasten.QuerySelectorAll(".fs-balken-bezeichnung").Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[]
                {
                    "Uniformjacke · 7.280,00 €",
                    "Hose · 3.410,00 €",
                    "Mütze · 965,00 €",
                }));
            Assert.That(kasten.QuerySelectorAll(".fs-balken-zahl").Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[] { "728000", "341000", "96500" }));
            // Die zweite Farbe, weil die Liste unter derselben Aufteilung mit anderen
            // Zahlen steht.
            Assert.That(kasten.QuerySelector(".fs-balken-fuellung")!.GetAttribute("class"),
                Does.Contain("fs-farbe-gut"));
        });
    }

    /// Ein leerer Bestand ergibt einen Satz statt dreier leerer Flaechen.
    [Test]
    public void Ohne_Ausruestung_steht_in_jedem_Diagramm_ein_Satz()
    {
        handler.Daten = new(0, 0, 0, 0, 0, []);

        var cut = Render<StatistikAusruestung>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Anschaffungswert"), Is.EqualTo("0,00 €"));
            Assert.That(cut.FindAll("[data-diagramm]"), Has.Count.EqualTo(3));
            Assert.That(cut.FindAll("[data-diagramm]").Count(k => k.TextContent.Contains("Keine Daten vorhanden.")),
                Is.EqualTo(3));
        });
    }

    [Test]
    public void Faellt_die_Auswertung_aus_meldet_die_Seite_es()
    {
        handler.Faellt = true;

        var cut = Render<StatistikAusruestung>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[role=alert]"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("[data-kennzahl]"), Is.Empty);
            // Die Bereichsnavigation bleibt stehen - sonst waere die Seite eine Sackgasse.
            Assert.That(cut.FindAll("nav a"), Has.Count.EqualTo(7));
        });
    }

    /// Ohne die Hervorhebung waere in der Navigation nicht zu sehen, wo man steht.
    [Test]
    public void Die_Bereichsnavigation_weist_auf_die_Ausruestung()
    {
        var cut = Render<StatistikAusruestung>();

        var aktuell = cut.FindAll("nav a[aria-current=page]");
        Assert.Multiple(() =>
        {
            Assert.That(aktuell, Has.Count.EqualTo(1));
            Assert.That(aktuell[0].TextContent.Trim(), Is.EqualTo("Ausrüstung"));
        });
    }
}
