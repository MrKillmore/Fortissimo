using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class KundeStatistikTests : SeitenTestBasis
{
    private sealed class ApiHandler(KundeAuftrittsStatistikDto antwort) : HttpMessageHandler
    {
        public List<string> Adressen { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            Adressen.Add(anfrage.RequestUri!.PathAndQuery);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(antwort, options: JsonVertrag.Optionen),
            });
        }
    }

    /// Die Datumsangaben im ECHTEN Drahtformat: `StatistikKunde.ZuIsoString`
    /// (Fortissimo.Api/Statistik/StatistikKunde.cs) erzeugt ausdruecklich
    /// "yyyy-MM-ddTHH:mm:ss.fffZ" - also "2019-05-04T00:00:00.000Z", nicht "2019-05-04".
    /// Mit der abgekuerzten Form pruefte der Test unten genau den Fall NICHT, vor dem sein
    /// eigener Kommentar warnt.
    private static KundeAuftrittsStatistikDto Bilanz(int anzahl = 7) =>
        new(anzahl, 5, 2, 123450, "2019-05-04T00:00:00.000Z", "2026-06-20T00:00:00.000Z",
            [new(2025, 3, 60000), new(2026, 2, 63450)],
            [new("Auftritt", 4), new("Umzug", 3)]);

    private IRenderedComponent<KundeStatistik> Gerendert(KundeAuftrittsStatistikDto antwort, out ApiHandler handler)
    {
        handler = new ApiHandler(antwort);
        Services.AddSingleton(ApiMit(handler));
        return Render<KundeStatistik>(p => p.Add(s => s.KundeId, 12));
    }

    [Test]
    public void Fragt_die_Auswertung_zu_diesem_Kunden_ab()
    {
        var cut = Gerendert(Bilanz(), out var handler);

        cut.WaitForState(() => handler.Adressen.Count > 0);
        Assert.That(handler.Adressen[0], Is.EqualTo("/api/statistik/kunde/12"));
    }

    /// Der Wert EINER bestimmten Kachel, gebunden ueber ihre Beschriftung (data-kennzahl,
    /// siehe Kennzahl.razor). Sechs Kacheln stehen nebeneinander; "irgendwo im Markup"
    /// unterscheidet sie nicht.
    private static string Kachel(IRenderedComponent<KundeStatistik> cut, string beschriftung) =>
        cut.Find($"div[data-kennzahl='{beschriftung}'] div.fs-kennzahl-wert").TextContent.Trim();

    /// Der Umsatz kommt in Cent und muss als deutscher Eurobetrag erscheinen - der Preis ist
    /// brutto, hier wird nichts auf- oder herausgerechnet (Merker fortissimo-preis-ist-brutto).
    ///
    /// SABOTAGE, gegen die die alte Fassung gruen blieb: in `KundeStatistik.razor` die
    /// Umsatzkachel mit einer Nachbarkachel vertauschen, oder `Anzeige.Euro` an einer
    /// beliebigen ANDEREN Stelle der Seite ausgeben. Die alte Fassung wartete nur darauf,
    /// dass "1.234,50 €" irgendwo im Markup auftaucht, und schloss mit `Assert.Pass()` -
    /// sie sagte nichts darueber, an welcher Kachel der Betrag steht. Dieselbe Schwaeche wie
    /// S2-7; hier im selben Durchgang mitgezogen.
    [Test]
    public void Zeigt_den_Umsatz_als_deutschen_Eurobetrag()
    {
        var cut = Gerendert(Bilanz(), out _);

        cut.WaitForState(() => cut.Markup.Contains("1.234,50 €"));
        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Umsatz gesamt"), Is.EqualTo("1.234,50 €"));
            // Die drei Zaehlkacheln daneben tragen ihre eigenen Zahlen - waeren zwei
            // Kacheln vertauscht, faellt es hier auf und nicht erst in der Handpruefung.
            Assert.That(Kachel(cut, "Termine gesamt"), Is.EqualTo("7"));
            Assert.That(Kachel(cut, "durchgeführt"), Is.EqualTo("5"));
            Assert.That(Kachel(cut, "storniert"), Is.EqualTo("2"));
        });
    }

    /// Die beiden Datumsangaben kommen als volle ISO-Zeichenkette
    /// ("2019-05-04T00:00:00.000Z") aus dem Backend, nicht als DateTime - sie muessen ohne
    /// Zeitzonenumrechnung als Tagesdatum erscheinen.
    ///
    /// SABOTAGE, gegen die eine auf "2019-05-04" verkuerzte Fixture gruen blieb: in
    /// `KundeStatistik.Tagesdatum` statt des Zuschnitts auf zehn Zeichen
    /// `Anzeige.Zeitpunkt(DateTime.Parse(iso))` schreiben (die naheliegende Falle). Mit der
    /// verkuerzten Fixture bliebe der Test gruen, weil ein blosses "2019-05-04" als
    /// Ortszeit-Mitternacht geparst wird und sich nicht verschiebt; mit dem echten
    /// Drahtformat wird aus UTC-Mitternacht nach Europe/Berlin der 04.05. um 02:00 - und bei
    /// einem Wert am Monatsanfang der Vortag.
    [Test]
    public void Zeigt_ersten_und_letzten_Termin_als_Tagesdatum()
    {
        var cut = Gerendert(Bilanz(), out _);

        cut.WaitForState(() => cut.Markup.Contains("04.05.2019"));
        // Jedes Datum an SEINER Kachel: "irgendwo im Markup" liesse ein Vertauschen von
        // Erstem und Letztem Termin durchgehen.
        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Erster Termin"), Is.EqualTo("04.05.2019"));
            Assert.That(Kachel(cut, "Letzter Termin"), Is.EqualTo("20.06.2026"));
        });
    }

    /// Der Inhalt EINES bestimmten Diagramms, gebunden ueber seine Ueberschrift
    /// (data-diagramm, siehe KundeStatistik.razor). Drei Balkenlisten stehen nebeneinander;
    /// "irgendwo im Markup" unterscheidet sie nicht.
    ///
    /// Befund B2 der Nachpruefung von 4c: Die drei Diagramme waren inhaltlich ueberhaupt
    /// nicht zugesichert. Beide ausgefuehrten Sabotagen - die drei `Daten`-Bindungen
    /// rotiert, und alle drei auf `Array.Empty<Balken>()` gesetzt (die Seite zeigte
    /// dann drei Mal "Keine Daten vorhanden.") - liessen 319 von 319 Tests gruen.
    private static IReadOnlyList<(string Bezeichnung, string Zahl)> Diagramm(
        IRenderedComponent<KundeStatistik> cut, string ueberschrift)
    {
        var kachel = cut.Find($"div[data-diagramm='{ueberschrift}']");
        // Die Ueberschrift steht nicht nur im Haken, sondern auch sichtbar in der Kachel -
        // sonst pruefte der Test seinen eigenen Selektor (dieselbe Falle wie B4 bei
        // Kennzahl, wo data-kennzahl und sichtbarer Text aus DEMSELBEN Parameter kamen).
        Assert.That(kachel.QuerySelector("h3")!.TextContent.Trim(), Is.EqualTo(ueberschrift));
        return [.. kachel.QuerySelectorAll("div.fs-balkenzeile").Select(z =>
            (z.QuerySelector("p.fs-balken-bezeichnung")!.TextContent.Trim(),
             z.QuerySelector("p.fs-balken-zahl")!.TextContent.Trim()))];
    }

    /// Jedes der drei Diagramme bekommt SEINE Datenreihe. Die Fixture ist so gewaehlt, dass
    /// ein Vertauschen auffaellt: Termine je Jahr und Nach Terminart tragen verschiedene
    /// Bezeichnungen, Umsatz je Jahr dieselben Jahre wie die Anzahl, aber andere Zahlen.
    [Test]
    public void Jedes_Diagramm_bekommt_seine_eigene_Datenreihe()
    {
        var cut = Gerendert(Bilanz(), out _);

        cut.WaitForState(() => cut.FindAll("div.fs-balkenzeile").Count == 6);
        Assert.Multiple(() =>
        {
            Assert.That(Diagramm(cut, "Termine je Jahr"),
                Is.EqualTo(new[] { ("2025", "3"), ("2026", "2") }));
            Assert.That(Diagramm(cut, "Nach Terminart"),
                Is.EqualTo(new[] { ("Auftritt", "4"), ("Umzug", "3") }));
        });
    }

    /// Der Umsatz steht in den Balken in vollen Euro - und der Mittelpunkt wird kaufmaennisch
    /// gerundet, nicht bankmaennisch.
    ///
    /// Befund B5 der Nachpruefung von 4c: `Math.Round(double)` rundet in .NET vorgabeweise
    /// zur GERADEN Zahl (MidpointRounding.ToEven), JavaScripts `Math.round` dagegen aufwaerts.
    /// Bei 63450 Cent zeigte die Blazor-Fassung 634 €, die Vorlage 635 €. 63450 ist deshalb
    /// kein beliebiger Fixture-Wert: An jedem anderen Betrag sind beide Verfahren gleich, und
    /// der Test bewiese nichts.
    [Test]
    public void Der_Jahresumsatz_wird_kaufmaennisch_auf_volle_Euro_gerundet()
    {
        var cut = Gerendert(Bilanz(), out _);

        cut.WaitForState(() => cut.FindAll("div.fs-balkenzeile").Count == 6);
        Assert.That(Diagramm(cut, "Umsatz je Jahr (€)"),
            Is.EqualTo(new[] { ("2025", "600 €"), ("2026", "635 €") }),
            "63450 ct sind 634,50 € - kaufmaennisch gerundet 635 €, wie in der Vorlage.");
    }

    [Test]
    public void Ohne_Termine_steht_ein_Satz_statt_lauter_Nullen()
    {
        var cut = Gerendert(Bilanz(anzahl: 0), out _);

        cut.WaitForState(() => cut.Markup.Contains("noch keine Termine erfasst"));
        Assert.That(cut.FindAll("div.fs-balken"), Is.Empty);
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));
        var cut = Render<KundeStatistik>(p => p.Add(s => s.KundeId, 12));

        cut.WaitForState(() => cut.Markup.Contains("Die Daten konnten nicht geladen werden."));
        Assert.Pass();
    }
}
