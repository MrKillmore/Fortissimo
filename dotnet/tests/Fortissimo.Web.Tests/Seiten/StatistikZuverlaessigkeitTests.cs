using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Zwei Quotenpaare mit VERSCHIEDENEN Grundgesamtheiten stehen hier nebeneinander:
/// `…Gesamt` zaehlt nur die aktiven Spieler, `…GesamtAlle` alle Mitglieder ueber alle
/// Jahre. Die Fixture traegt deshalb vier verschiedene Quoten - waeren zwei davon gleich,
/// liessen sich die Kacheln vertauschen, ohne dass ein Test rot wuerde.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class StatistikZuverlaessigkeitTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public ZuverlaessigkeitStatistikDto Daten { get; set; } = Fixture();
        public bool Faellt { get; set; }

        /// Die Attrappe wertet den PFAD aus und wirft bei einem unerwarteten - sonst waere
        /// sie ein Sammelzweig, der jede Anfrage gleich beantwortet, und der Pfad in
        /// `ApiClient` haenge an nichts (Befund M-3, dort per Sabotage belegt).
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (!pfad.EndsWith("statistik/zuverlaessigkeit", StringComparison.Ordinal))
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

    /// Fixture-Regel, nachgerechnet: Die vier Quoten ergeben 83, 9, 62 und 12 Prozent -
    /// vier verschiedene Zahlen, keine davon 0 oder 100. Auch die vier Bezugstexte
    /// ("34 von 41", "3 von 34", "57 von 92", "7 von 57") sind paarweise verschieden.
    /// Die Mitglieder-Ids sind 14, 23 und 35 - nie 1 und nie gleich.
    ///
    /// Je Liste steht ein Eintrag drin, den der Filter der Seite herausnehmen MUSS:
    /// "Nie Gefragt" mit `Nenner = 0` in der Zusagequote, "Carla Windt" mit `Zaehler = 0`
    /// in der No-Show-Liste. Die beiden Bedingungen sind verschieden, und genau das
    /// pruefen zwei Tests.
    private static ZuverlaessigkeitStatistikDto Fixture(
        QuoteEintrag? zusageGesamt = null,
        List<MitgliedQuoteEintrag>? jeMitglied = null,
        List<MitgliedQuoteEintrag>? noShows = null) =>
        new(zusageGesamt ?? new(34, 41, 0.83),
            new(57, 92, 0.62),
            jeMitglied ?? [
                new(14, "Bernd Ohlert", 9, 13, 0.69),
                new(23, "Carla Windt", 11, 12, 0.92),
                new(35, "Nie Gefragt", 0, 0, null),
            ],
            new(3, 34, 0.09),
            new(7, 57, 0.12),
            noShows ?? [
                new(14, "Bernd Ohlert", 2, 13, 0.15),
                new(35, "Doris Klemm", 4, 17, 0.24),
                // Zugesagt und nie gefehlt - gehoert nicht in die Liste "nicht erschienen".
                new(23, "Carla Windt", 0, 12, 0.0),
            ]);

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private static string Kachel(IRenderedComponent<StatistikZuverlaessigkeit> cut, string beschriftung) =>
        cut.Find($"[data-kennzahl='{beschriftung}'] .fs-kennzahl-wert").TextContent.Trim();

    private static string Hinweis(IRenderedComponent<StatistikZuverlaessigkeit> cut, string beschriftung) =>
        cut.Find($"[data-kennzahl='{beschriftung}']").TextContent;

    /// SABOTAGE (Schritt 8, Nr. 6 - die wichtigste): `ZusageQuoteGesamt` und
    /// `ZusageQuoteGesamtAlle` vertauschen. Dann stehen 62 % und 83 % ueber Kreuz, und
    /// genau dieser Test faellt - er ist die Probe auf die Populationsabgrenzung.
    [Test]
    public void Die_vier_Kennzahlen_halten_die_beiden_Quotenpaare_auseinander()
    {
        var cut = Render<StatistikZuverlaessigkeit>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Zusagequote aktive Spieler"), Is.EqualTo("83 %"));
            Assert.That(Kachel(cut, "Nicht erschienen (aktive Spieler)"), Is.EqualTo("9 %"));
            Assert.That(Kachel(cut, "Zusagequote über alles"), Is.EqualTo("62 %"));
            Assert.That(Kachel(cut, "Nicht erschienen (über alles)"), Is.EqualTo("12 %"));
        });
    }

    [Test]
    public void Die_Hinweise_nennen_Zaehler_und_Nenner()
    {
        var cut = Render<StatistikZuverlaessigkeit>();

        Assert.Multiple(() =>
        {
            Assert.That(Hinweis(cut, "Zusagequote aktive Spieler"), Does.Contain("34 von 41"));
            Assert.That(Hinweis(cut, "Nicht erschienen (aktive Spieler)"), Does.Contain("3 von 34"));
            Assert.That(Hinweis(cut, "Nicht erschienen (über alles)"), Does.Contain("7 von 57"));
        });
    }

    /// Die beiden Quotenpaare haben verschiedene Grundgesamtheiten - und genau EINE
    /// Beschriftung der Vorlage sagt es. Sie wird woertlich uebernommen.
    [Test]
    public void Der_Hinweis_ueber_alles_nennt_die_Grundgesamtheit()
    {
        var cut = Render<StatistikZuverlaessigkeit>();

        Assert.Multiple(() =>
        {
            Assert.That(Hinweis(cut, "Zusagequote über alles"),
                Does.Contain("57 von 92 · alle Mitglieder, alle Jahre"));
            // Das Gegenstueck traegt den Zusatz NICHT - es zaehlt eine andere Population.
            Assert.That(Hinweis(cut, "Zusagequote aktive Spieler"), Does.Not.Contain("alle Jahre"));
        });
    }

    /// `null` heisst "es gab nichts zu zaehlen", nicht "null Prozent". Wer nie gefragt
    /// wurde, hat keine Zusagequote von 0 %.
    ///
    /// SABOTAGE (Schritt 8, Nr. 1): in `Diagrammrechnung.Quote` `?? 0` statt `—`.
    [Test]
    public void Eine_Quote_von_null_ist_ein_Gedankenstrich()
    {
        handler.Daten = Fixture(zusageGesamt: new(0, 0, null));

        var cut = Render<StatistikZuverlaessigkeit>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Zusagequote aktive Spieler"), Is.EqualTo("—"));
            Assert.That(Kachel(cut, "Zusagequote aktive Spieler"), Is.Not.EqualTo("0 %"));
        });
    }

    /// SABOTAGE (Schritt 8, Nr. 4): den Filter `Nenner > 0` streichen - dann stuende
    /// "Nie Gefragt · 0 von 0" mit 0 % in der Liste, also als unzuverlaessigstes Mitglied.
    [Test]
    public void Wer_nie_gefragt_wurde_steht_nicht_in_der_Zusagequote()
    {
        var cut = Render<StatistikZuverlaessigkeit>();

        var kasten = cut.Find("[data-diagramm='Zusagequote je Mitglied']");
        var labels = kasten.QuerySelectorAll(".fs-balken-bezeichnung").Select(e => e.TextContent.Trim()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(labels, Has.Count.EqualTo(2));
            Assert.That(kasten.TextContent, Does.Not.Contain("Nie Gefragt"));
            // Die beiden uebrigen sind da - der Filter nimmt nicht zu viel weg.
            Assert.That(kasten.TextContent, Does.Contain("Bernd Ohlert"));
            Assert.That(kasten.TextContent, Does.Contain("Carla Windt"));
        });
    }

    /// Die Bedingung ist hier eine ANDERE als bei der Zusagequote: `Zaehler > 0`.
    ///
    /// SABOTAGE (Schritt 8, Nr. 5): `Zaehler > 0` durch `Nenner > 0` ersetzen - dann
    /// stuende Carla Windt mit 0 % in der Liste "Zugesagt, aber nicht erschienen",
    /// obwohl sie nie gefehlt hat.
    [Test]
    public void Wer_nie_gefehlt_hat_steht_nicht_in_der_No_Show_Liste()
    {
        var cut = Render<StatistikZuverlaessigkeit>();

        var kasten = cut.Find("[data-diagramm='Zugesagt, aber nicht erschienen']");

        Assert.Multiple(() =>
        {
            Assert.That(kasten.QuerySelectorAll(".fs-balken-bezeichnung"), Has.Count.EqualTo(2));
            Assert.That(kasten.TextContent, Does.Not.Contain("Carla Windt"));
            Assert.That(kasten.TextContent, Does.Contain("Doris Klemm"));
        });
    }

    [Test]
    public void Das_Label_nennt_Name_und_Bezug()
    {
        var cut = Render<StatistikZuverlaessigkeit>();

        var kasten = cut.Find("[data-diagramm='Zusagequote je Mitglied']");
        var labels = kasten.QuerySelectorAll(".fs-balken-bezeichnung").Select(e => e.TextContent.Trim()).ToList();
        var werte = kasten.QuerySelectorAll(".fs-balken-zahl").Select(e => e.TextContent.Trim()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(labels, Is.EqualTo(new[] { "Bernd Ohlert · 9 von 13", "Carla Windt · 11 von 12" }));
            // Die Quote steht in Prozentpunkten daneben, nicht als 0,69.
            Assert.That(werte, Is.EqualTo(new[] { "69%", "92%" }));
        });
    }

    /// Der eigene Satz, NICHT "Keine Daten vorhanden." der BalkenListe - "keine Daten"
    /// klingt nach Ausfall, nicht nach "alles gut".
    [Test]
    public void Eine_leere_No_Show_Liste_sagt_dass_niemand_gefehlt_hat()
    {
        handler.Daten = Fixture(noShows: [
            new(14, "Bernd Ohlert", 0, 13, 0.0),
            new(23, "Carla Windt", 0, 12, 0.0),
        ]);

        var cut = Render<StatistikZuverlaessigkeit>();

        var kasten = cut.Find("[data-diagramm='Zugesagt, aber nicht erschienen']");

        Assert.Multiple(() =>
        {
            Assert.That(kasten.TextContent, Does.Contain("Niemand hat zugesagt und gefehlt."));
            Assert.That(kasten.TextContent, Does.Not.Contain("Keine Daten vorhanden."));
            Assert.That(kasten.QuerySelectorAll(".fs-balken"), Is.Empty);
            // Die erste Liste steht weiter - es fehlt genau die zweite.
            Assert.That(cut.Find("[data-diagramm='Zusagequote je Mitglied']")
                .QuerySelectorAll(".fs-balken"), Has.Count.EqualTo(2));
        });
    }

    /// Zwei Listen nebeneinander, die Gegenteiliges zeigen - ohne verschiedene Farben
    /// saehen sie gleich aus.
    [Test]
    public void Die_beiden_Listen_haben_verschiedene_Farben()
    {
        var cut = Render<StatistikZuverlaessigkeit>();

        var zusagen = cut.Find("[data-diagramm='Zusagequote je Mitglied']")
            .QuerySelector(".fs-balken-fuellung")!.GetAttribute("class")!;
        var noShows = cut.Find("[data-diagramm='Zugesagt, aber nicht erschienen']")
            .QuerySelector(".fs-balken-fuellung")!.GetAttribute("class")!;

        Assert.Multiple(() =>
        {
            Assert.That(noShows, Does.Contain("fs-farbe-kritisch"));
            Assert.That(zusagen, Does.Not.Contain("fs-farbe-kritisch"));
            Assert.That(zusagen, Is.Not.EqualTo(noShows));
        });
    }

    [Test]
    public void Faellt_die_Auswertung_aus_meldet_die_Seite_es()
    {
        handler.Faellt = true;

        var cut = Render<StatistikZuverlaessigkeit>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("[role=alert]"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("[data-kennzahl]"), Is.Empty);
            Assert.That(cut.FindAll("nav a"), Has.Count.EqualTo(7));
        });
    }

    [Test]
    public void Namen_verlinken_auf_die_Detailseite()
    {
        var ziele = Render<StatistikZuverlaessigkeit>().FindAll("a").Select(a => a.GetAttribute("href")).ToList();

        Assert.That(ziele, Does.Contain("/statistik/zuverlaessigkeit/14?art=Zusagen"));
        Assert.That(ziele, Does.Contain("/statistik/zuverlaessigkeit/35?art=Fehlt"));
    }

}
