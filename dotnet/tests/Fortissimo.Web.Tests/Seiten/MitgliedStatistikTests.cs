using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class MitgliedStatistikTests : SeitenTestBasis
{
    private sealed class ApiHandler(MitgliedZusageStatistikDto antwort) : HttpMessageHandler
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

    private IRenderedComponent<MitgliedStatistik> Gerendert(MitgliedZusageStatistikDto antwort, out ApiHandler handler)
    {
        handler = new ApiHandler(antwort);
        Services.AddSingleton(ApiMit(handler));
        return Render<MitgliedStatistik>(p => p.Add(s => s.MitgliedId, 4));
    }

    private static MitgliedZusageStatistikDto Bilanz(int moeglich = 40) =>
        new(moeglich, 31, 6, 3, 34, 28, 0.775, 0.8235294117647058, 3,
            [new(2025, 22, 18, 16), new(2026, 18, 13, 12)]);

    [Test]
    public void Fragt_die_Auswertung_zu_diesem_Mitglied_ab()
    {
        var cut = Gerendert(Bilanz(), out var handler);

        cut.WaitForState(() => handler.Adressen.Count > 0);
        Assert.That(handler.Adressen[0], Is.EqualTo("/api/statistik/mitglied/4"));
    }

    /// Die Quoten kommen als Anteil (0..1) und muessen als ganze Prozent erscheinen -
    /// wortgleich zur Vorlage (Math.round(quote * 100)). Jede Zahl an IHRER Kachel: 0.775
    /// ist die Zusagequote, 0.8235… die Teilnahmequote - vertauscht waere beides plausibel
    /// und trotzdem falsch (Befund S2-7).
    [Test]
    public void Zeigt_die_Quoten_als_ganze_Prozent()
    {
        var cut = Gerendert(Bilanz(), out _);

        cut.WaitForState(() => cut.Markup.Contains("78 %"));
        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Zusagequote"), Is.EqualTo("78 %"));
            Assert.That(Kachel(cut, "Teilnahmequote"), Is.EqualTo("82 %"));
        });
    }

    /// Der Wert EINER bestimmten Kachel, gebunden ueber ihre Beschriftung (data-kennzahl).
    private static string Kachel(IRenderedComponent<MitgliedStatistik> cut, string beschriftung) =>
        cut.Find($"div[data-kennzahl='{beschriftung}'] div.fs-kennzahl-wert").TextContent.Trim();

    /// Der Testhaken `data-kennzahl` war da, wurde aber nur fuer zwei der sechs Kacheln
    /// benutzt: Die vier ZAHL-Kacheln und saemtliche Fussnoten hingen an keiner Zusicherung,
    /// ein Tausch von "zugesagt" und "teilgenommen" blieb gruen (Befund B7 der
    /// Nachpruefung). Zur Laufzeit sind 31 zugesagt und 28 teilgenommen beide plausibel -
    /// der Tausch faellt niemandem auf und verfaelscht die Beurteilung eines Mitglieds.
    ///
    /// Die Zahlen der Fixture sind paarweise verschieden (40 / 31 / 28 / 3), ein Tausch
    /// zweier Kacheln ist also ueberhaupt sichtbar.
    [Test]
    public void Jede_Zahl_steht_an_ihrer_eigenen_Kachel()
    {
        var cut = Gerendert(Bilanz(), out _);

        cut.WaitForState(() => cut.FindAll("div[data-kennzahl]").Count == 6);
        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Mögliche Auftritte"), Is.EqualTo("40"));
            Assert.That(Kachel(cut, "zugesagt"), Is.EqualTo("31"));
            Assert.That(Kachel(cut, "teilgenommen"), Is.EqualTo("28"));
            Assert.That(Kachel(cut, "Nicht erschienen"), Is.EqualTo("3"));
            // Die Fussnote nennt die Bezugsgroesse - ohne sie liest niemand die 28 richtig.
            Assert.That(cut.Find("div[data-kennzahl='teilgenommen']").TextContent,
                Does.Contain("von 34 durchgeführten"));
        });
    }

    /// Eine `null`-Antwort (JSON `null`, vom `!` im ApiClient durchgereicht) ergab einen
    /// vollstaendig leeren Reiter: `Leer` hing an `bilanz is { Moeglich: 0 }`, `Laeuft` war
    /// false, `Fehler` null - und der `@if (bilanz is { } b)`-Block rendert nichts
    /// (Befund B15 der Nachpruefung). Eine leere Flaeche ohne Satz ist keine Auskunft.
    [Test]
    public void Eine_leere_Antwort_ergibt_einen_Satz_statt_einer_leeren_Flaeche()
    {
        Services.AddSingleton(ApiMit(new NullHandler()));
        var cut = Render<MitgliedStatistik>(p => p.Add(s => s.MitgliedId, 4));

        cut.WaitForState(() => cut.Markup.Contains("noch keine durchgeführten Termine"));
        Assert.Pass();
    }

    /// Antwortet mit JSON `null` - nicht mit einem Fehlerstatus und nicht mit einem leeren
    /// Objekt. Genau das reicht `Api.MitgliedStatistik` ueber seinen `!`-Operator durch.
    private sealed class NullHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("null", System.Text.Encoding.UTF8, "application/json"),
            });
    }

    /// Eine Quote kann null sein (nichts Moegliches) - dann ein Gedankenstrich, nicht "0 %".
    /// "keine Grundlage" und "nie zugesagt" sind zweierlei.
    ///
    /// SABOTAGE, gegen die eine schwaechere Fassung gruen bliebe: in
    /// `MitgliedStatistik.razor` die beiden Quotenkacheln vertauschen
    /// (`Wert="@Prozent(b.TeilnahmeQuote)" Beschriftung="Zusagequote"` und umgekehrt). Ein
    /// Test, der nur suchte, ob IRGENDEINE der sechs Kacheln einen Gedankenstrich traegt,
    /// sagte darueber nichts - und `Zeigt_die_Quoten_als_ganze_Prozent` bliebe gruen, suchte
    /// es "78 %" und "82 %" nur irgendwo im Markup.
    [Test]
    public void Eine_fehlende_Quote_ergibt_einen_Gedankenstrich()
    {
        var cut = Gerendert(Bilanz() with { ZusageQuote = null }, out _);

        cut.WaitForState(() => cut.Markup.Contains("Zusagequote"));
        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Zusagequote"), Is.EqualTo("–"));
            // Die Nachbarkachel ist NICHT betroffen - sonst waere der Gedankenstrich
            // womoeglich ein globaler Fehlzustand statt einer Eigenschaft dieser Zahl.
            Assert.That(Kachel(cut, "Teilnahmequote"), Is.EqualTo("82 %"));
        });
    }

    /// Die Jahresbalken sind je Jahr eigens skaliert: Die volle Breite sind die MOEGLICHEN
    /// Auftritte DIESES Jahres, nicht das Maximum ueber alle Jahre. Sonst waeren die Quoten
    /// zweier Jahre nicht vergleichbar (CLAUDE.md, Diagrammregel).
    [Test]
    public void Die_Jahresbalken_sind_je_Jahr_eigens_skaliert()
    {
        var cut = Gerendert(Bilanz(), out _);

        cut.WaitForState(() => cut.FindAll("div.fs-jahresbalken").Count == 2);
        var jahre = cut.FindAll("div.fs-jahresbalken");
        // 2025: 18 von 22 zugesagt = 82 %, 16 von 22 teilgenommen = 73 %
        Assert.That(jahre[0].QuerySelector("div.fs-jahresbalken-zugesagt")!.GetAttribute("style"),
            Does.Contain("width:82%"));
        Assert.That(jahre[0].QuerySelector("div.fs-jahresbalken-teilgenommen")!.GetAttribute("style"),
            Does.Contain("width:73%"));
        // 2026: 13 von 18 = 72 %, 12 von 18 = 67 %
        Assert.That(jahre[1].QuerySelector("div.fs-jahresbalken-zugesagt")!.GetAttribute("style"),
            Does.Contain("width:72%"));
    }

    /// Befund B1 der Handpruefung: Die Werteangabe neben dem Balken trug `fs-balken-zahl`,
    /// und die Klasse setzt `white-space: nowrap; flex-shrink: 0` - gedacht fuer kurze Zahlen
    /// ("7", "350 €"), hier aber auf einem ganzen Satz. Die Zeile konnte weder umbrechen noch
    /// schrumpfen und schob den Seitenrumpf waagerecht: gemessen scrollWidth 439 bei
    /// clientWidth 400 UND 360. Der Rumpf darf bei 400 px nicht waagerecht scrollen.
    ///
    /// Was hier steht, ist die im Test erreichbare Haelfte des Nachweises: an welcher Klasse
    /// die Zeile haengt. Dass es danach keinen Ueberlauf mehr gibt, ist im Browser gemessen
    /// (400/360 px, vorher 439, nachher gleich der clientWidth).
    [Test]
    public void Die_Werteangabe_am_Jahresbalken_darf_umbrechen()
    {
        var cut = Gerendert(Bilanz(), out _);

        cut.WaitForState(() => cut.FindAll("div.fs-jahresbalken").Count == 2);
        var zeile = cut.FindAll("div.fs-jahresbalken")[0]
            .QuerySelectorAll("p")
            .Single(e => e.TextContent.Contains("teilgenommen"));
        Assert.Multiple(() =>
        {
            Assert.That(zeile.TextContent.Trim(), Does.StartWith("16 teilgenommen"));
            Assert.That(zeile.ClassList, Does.Not.Contain("fs-balken-zahl"),
                "Die Klasse der kurzen Zahlen setzt nowrap - auf einem ganzen Satz laeuft die Seite damit ueber.");
            Assert.That(zeile.ClassList, Does.Contain("fs-jahresbalken-werte"));
        });
    }

    [Test]
    public void Ohne_moegliche_Auftritte_steht_ein_Satz_statt_lauter_Nullen()
    {
        var cut = Gerendert(Bilanz(moeglich: 0), out _);

        cut.WaitForState(() => cut.Markup.Contains("noch keine durchgeführten Termine"));
        Assert.That(cut.FindAll("div.fs-jahresbalken"), Is.Empty);
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));
        var cut = Render<MitgliedStatistik>(p => p.Add(s => s.MitgliedId, 4));

        cut.WaitForState(() => cut.Markup.Contains("Die Daten konnten nicht geladen werden."));
        Assert.Pass();
    }
}
