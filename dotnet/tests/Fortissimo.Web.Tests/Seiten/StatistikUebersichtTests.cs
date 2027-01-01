using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Der Ueberblick zieht seine sechs Kacheln aus fuenf verschiedenen Auswertungen. Geprueft
/// wird jede Kachel einzeln ueber `[data-kennzahl]` - ohne den Haken bliebe ein Vertauschen
/// zweier Kacheln unbemerkt (Befund S2-7).
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class StatistikUebersichtTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public MitgliederStatistikDto Mitglieder { get; set; } = MitgliederFixture();
        public TerminStatistikDto Termine { get; set; } = TermineFixture();
        public ZuverlaessigkeitStatistikDto Zuverlaessigkeit { get; set; } = ZuverlaessigkeitFixture();
        public AusruestungsStatistikDto Ausruestung { get; set; } = AusruestungFixture();
        public NotenarchivStatistikDto Notenarchiv { get; set; } = NotenarchivFixture();

        /// Welcher Pfad mit einem Fehler beantwortet wird - fuer die Probe, dass ein
        /// Ausfall die uebrigen Kacheln stehen laesst.
        public string? Faellt { get; set; }

        public List<JahresUeberblickDto> Jahre { get; set; } =
        [
            new(2026, 12, 250000, new(30, 40, 0.75), new(2, 30, 2.0 / 30), 3, 1),
            new(2025, 21, 800000, new(0, 0, null), new(0, 0, null), 5, 4),
        ];

        public List<string> Anfragen { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            Anfragen.Add(pfad);

            if (Faellt is not null && pfad.EndsWith(Faellt, StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
                {
                    Content = new StringContent("{\"message\":\"kaputt\"}", System.Text.Encoding.UTF8, "application/json"),
                });

            // Jeder Pfad seine eigene Auswertung: Ein Sammelzweig, der alle gleich
            // beantwortet, machte jede Kachelzusicherung wertlos (4c-Lehre 7).
            object rumpf = pfad switch
            {
                var p when p.EndsWith("statistik/jahre", StringComparison.Ordinal) => Jahre,
                var p when p.EndsWith("statistik/mitglieder", StringComparison.Ordinal) => Mitglieder,
                var p when p.EndsWith("statistik/termine", StringComparison.Ordinal) => Termine,
                var p when p.EndsWith("statistik/zuverlaessigkeit", StringComparison.Ordinal) => Zuverlaessigkeit,
                var p when p.EndsWith("statistik/ausruestung", StringComparison.Ordinal) => Ausruestung,
                var p when p.EndsWith("statistik/notenarchiv", StringComparison.Ordinal) => Notenarchiv,
                _ => throw new InvalidOperationException($"unerwarteter Pfad: {pfad}"),
            };

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(rumpf, rumpf.GetType(), options: JsonVertrag.Optionen),
            });
        }
    }

    /// Fixture-Regel: kein Feld traegt den Wert, den ein leeres Formular ohnehin haette -
    /// keine 0, kein null, keine leere Liste, und jede Liste hat mehr als einen Eintrag mit
    /// verschiedenen Zahlen.
    private static MitgliederStatistikDto MitgliederFixture(int gesamt = 47) =>
        new(gesamt,
            [new("männlich", 30), new("weiblich", 17)],
            [new("30–39", 12), new("40–49", 9)],
            [new("aktiv", 41), new("passiv", 6)],
            [new("Trompete", 8), new("Klarinette", 5)],
            [new("Marsch", [new("Piccolo", 7), new("Lyra", 3)]),
             new("Konzert", [new("Marimba", 6), new("Lyra", 4)])],
            13.7,
            [new(2024, 4, 2, 45), new(2025, 6, 3, 48)],
            [new("52", 9), new("54", 4)],
            [new("48", 6), new("50", 3)]);

    private static TerminStatistikDto TermineFixture(int einnahmenCent = 123456) =>
        new([new("Umzug", 4), new("Konzert", 7), new("Ständchen", 2)],
            new(9, 4),
            [new(2024, 11), new(2025, 13)],
            einnahmenCent,
            [new("Umzug", 80000), new("Konzert", 43456)],
            [],
            new(new(6, 19), [new(2024, 3), new(2025, 5)]));

    private static ZuverlaessigkeitStatistikDto ZuverlaessigkeitFixture(double? quote = 0.875) =>
        new(new(35, 40, quote),
            new(120, 160, 0.75),
            [new(7, "Meier", 18, 20, 0.9)],
            new(3, 40, 0.075),
            new(9, 160, 0.05625),
            [new(7, "Meier", 2, 20, 0.1)]);

    private static AusruestungsStatistikDto AusruestungFixture(int ausgegeben = 63) =>
        new(112, 44, ausgegeben, 5, 987654, [new("Jacke", 40, 640000), new("Hose", 23, 347654)]);

    private static NotenarchivStatistikDto NotenarchivFixture(int repertoire = 86) =>
        new(1139, repertoire,
            [new("Marsch", 300), new("Polka", 120)],
            [new("Konzert", 90), new("Umzug", 60)],
            [new("leicht", 200), new("mittel", 150)]);

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private static string Kachel(IRenderedComponent<StatistikUebersicht> cut, string beschriftung) =>
        cut.Find($"[data-kennzahl='{beschriftung}'] .fs-kennzahl-wert").TextContent.Trim();

    [Test]
    public void Die_sechs_Kacheln_zeigen_ihre_Zahlen()
    {
        var cut = Render<StatistikUebersicht>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Mitglieder"), Is.EqualTo("47"));
            Assert.That(Kachel(cut, "Termine"), Is.EqualTo("13"));
            Assert.That(Kachel(cut, "Einnahmen"), Is.EqualTo("1.234,56 €"));
            Assert.That(Kachel(cut, "Zusagequote"), Is.EqualTo("88 %"));
            Assert.That(Kachel(cut, "Stücke im Repertoire"), Is.EqualTo("86"));
            Assert.That(Kachel(cut, "Ausrüstung ausgegeben"), Is.EqualTo("63"));
        });
    }

    /// Es gibt keinen Endpunkt "Anzahl Termine" - die Summe der Terminarten ist sie.
    [Test]
    public void Die_Terminzahl_ist_die_Summe_der_Terminarten()
    {
        handler.Termine = TermineFixture() with
        {
            AnzahlNachTerminart = [new("Umzug", 4), new("Konzert", 7), new("Ständchen", 2)],
        };

        Assert.That(Kachel(Render<StatistikUebersicht>(), "Termine"), Is.EqualTo("13"));
    }

    [Test]
    public void Die_Einnahmen_stehen_in_Euro()
    {
        handler.Termine = TermineFixture(einnahmenCent: 987650);

        Assert.That(Kachel(Render<StatistikUebersicht>(), "Einnahmen"), Is.EqualTo("9.876,50 €"));
    }

    /// .NETs Math.Round rundet den Mittelpunkt vorgabeweise zur geraden Zahl - 0,875
    /// ergaebe damit "88" nur zufaellig. Bei 0,865 traeten die Wege auseinander:
    /// AwayFromZero 87, ToEven 86.
    [Test]
    public void Die_Zusagequote_wird_aufwaerts_gerundet()
    {
        handler.Zuverlaessigkeit = ZuverlaessigkeitFixture(quote: 0.865);

        Assert.That(Kachel(Render<StatistikUebersicht>(), "Zusagequote"), Is.EqualTo("87 %"));
    }

    /// `Quote` ist `double?`: null heisst "es gab nichts zu zaehlen", nicht "null Prozent".
    [Test]
    public void Eine_Quote_von_null_ist_ein_Gedankenstrich()
    {
        handler.Zuverlaessigkeit = ZuverlaessigkeitFixture(quote: null);

        Assert.That(Kachel(Render<StatistikUebersicht>(), "Zusagequote"), Is.EqualTo("—"));
    }

    /// Jede Auswertung laeuft fuer sich - faellt eine aus, bleiben die uebrigen Zahlen
    /// stehen, statt dass die ganze Seite leer ist.
    [Test]
    public void Faellt_eine_Auswertung_aus_bleiben_die_uebrigen_stehen()
    {
        handler.Faellt = "statistik/termine";

        var cut = Render<StatistikUebersicht>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Mitglieder"), Is.EqualTo("47"));
            Assert.That(Kachel(cut, "Termine"), Is.EqualTo("—"));
            Assert.That(Kachel(cut, "Einnahmen"), Is.EqualTo("—"));
            // Die uebrigen vier Auswertungen laufen weiter - der Ausfall bricht die
            // Kette nicht ab.
            Assert.That(Kachel(cut, "Stücke im Repertoire"), Is.EqualTo("86"));
            // Und kein Alarm ueber der Seite: Fuenf von sechs Zahlen sind mehr wert.
            Assert.That(cut.FindAll("[role=alert]"), Is.Empty);
        });
    }

    [Test]
    public void Die_sechs_Karten_fuehren_in_die_Einzelauswertungen()
    {
        var cut = Render<StatistikUebersicht>();

        var ziele = cut.FindAll("a.fs-bereichskarte").Select(a => a.GetAttribute("href")).ToList();
        Assert.That(ziele, Is.EqualTo(new[]
        {
            "/statistik/mitglieder", "/statistik/termine", "/statistik/zuverlaessigkeit",
            "/statistik/probenplanung", "/statistik/ausruestung", "/statistik/notenarchiv",
        }));
    }

    /// Die Karte steht in der Textfarbe, nicht in der Verweisfarbe. Ein `MudLink` OHNE
    /// `Color` ist `Color.Primary` und traegt `mud-primary-text`, das MudBlazor mit
    /// `!important` setzt - eine eigene CSS-Regel `color: inherit` konnte das nie schlagen
    /// (Befund M-1; die wirkungslose Regel ist entfernt). bUnit rechnet kein CSS, wohl aber
    /// die Klassenliste: SABOTAGE - `Color="Color.Inherit"` am MudLink streichen, dann ist
    /// dieser Test rot.
    [Test]
    public void Die_Karten_stehen_nicht_in_der_Verweisfarbe()
    {
        var cut = Render<StatistikUebersicht>();

        var klassen = cut.FindAll("a.fs-bereichskarte").Select(a => a.GetAttribute("class")!).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(klassen, Has.Count.EqualTo(6));
            Assert.That(klassen, Is.All.Contain("mud-inherit-text"));
            Assert.That(klassen, Has.None.Contain("mud-primary-text"));
        });
    }

    /// Abwesenheitszusicherung: Keine der sechs Kacheln zeigt eine Probenzahl, und eine
    /// Anfrage, die niemand liest, ist eine Anfrage zu viel. Die Vorlage ruft ebenfalls
    /// genau fuenf.
    ///
    /// SABOTAGE (Schritt 14, Nr. 7): ein `Api.StatistikProbenplanung()` in
    /// `OnInitializedAsync` ergaenzen - dann ist dieser Test rot.
    [Test]
    public void Die_Probenstatistik_wird_NICHT_geladen()
    {
        Render<StatistikUebersicht>();

        Assert.Multiple(() =>
        {
            Assert.That(handler.Anfragen, Has.Count.EqualTo(6), "genau sechs Auswertungen");
            Assert.That(handler.Anfragen, Has.None.Contains("probenplanung"));
        });
    }

    [Test]
    public void Jahresblock_zeigt_das_neueste_Jahr()
    {
        var cut = Render<StatistikUebersicht>();

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Termine im Jahr"), Is.EqualTo("12"));
            Assert.That(Kachel(cut, "Einnahmen im Jahr"), Is.EqualTo("2.500,00 €"));
            Assert.That(Kachel(cut, "Zusagequote im Jahr"), Is.EqualTo("75 %"));
            Assert.That(Kachel(cut, "Nicht erschienen im Jahr"), Is.EqualTo("7 %"));
            Assert.That(Kachel(cut, "Eintritte"), Is.EqualTo("3"));
            Assert.That(Kachel(cut, "Austritte"), Is.EqualTo("1"));
        });
    }

    [Test]
    public async Task Jahreswahl_wechselt_die_Zahlen_und_ohne_Zusagen_steht_ein_Strich()
    {
        var cut = Render<StatistikUebersicht>();
        var wahl = cut.FindComponent<MudBlazor.MudSelect<int>>();

        await cut.InvokeAsync(() => wahl.Instance.ValueChanged.InvokeAsync(2025));

        Assert.Multiple(() =>
        {
            Assert.That(Kachel(cut, "Termine im Jahr"), Is.EqualTo("21"));
            Assert.That(Kachel(cut, "Zusagequote im Jahr"), Is.EqualTo("—"));
        });
    }

    [Test]
    public void Ausfall_der_Jahre_laesst_die_uebrigen_Kacheln_stehen()
    {
        handler.Faellt = "statistik/jahre";

        var cut = Render<StatistikUebersicht>();

        Assert.That(Kachel(cut, "Mitglieder"), Is.EqualTo("47"));
        Assert.That(cut.FindAll("[data-kennzahl='Termine im Jahr']"), Is.Empty);
    }


    [Test]
    public void Vorbelegt_ist_das_laufende_Jahr_auch_wenn_ein_spaeteres_vorliegt()
    {
        var jetzt = Fortissimo.Web.Common.Anzeige.NachBerlin(DateTime.UtcNow).Year;
        handler.Jahre =
        [
            new(jetzt + 1, 99, 0, new(0, 0, null), new(0, 0, null), 0, 0),
            new(jetzt, 7, 0, new(0, 0, null), new(0, 0, null), 0, 0),
        ];

        Assert.That(Kachel(Render<StatistikUebersicht>(), "Termine im Jahr"), Is.EqualTo("7"));
    }

}
