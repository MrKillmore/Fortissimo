using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Musikstuecke;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class MusikstueckeTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<MusikstueckDto> Stuecke { get; set; } = [];

        /// Beide Listen mehrelementig, und der Fixture-Wert ist je der ZWEITE (Genre 41 von
        /// {40, 41}, Vortragsart 53 von {52, 53}). "Marsch" steht absichtlich in BEIDEN
        /// Listen unter verschiedenen Ids: Greift der Code in die falsche Liste, findet er
        /// die Id dort nicht und zeigt "#41" bzw. "#53" - mit je einelementigen Listen und
        /// erster Id bliebe so ein Griff teils unauffaellig (Befund S2-4).
        public List<StammdatenWertDto> Genres { get; set; } =
            [new(40, 7, "Polka", 5, true), new(41, 7, "Marsch", 10, true)];

        public List<StammdatenWertDto> Vortragsarten { get; set; } =
            [new(52, 8, "Marsch", 10, true), new(53, 8, "Konzert", 20, true)];

        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (pfad.Contains("/stammdaten/notengattungen")) return Antwort(Genres);
            if (pfad.Contains("/stammdaten/vortragsarten")) return Antwort(Vortragsarten);
            if (pfad.Contains("dateianhaenge")) return Antwort(new List<Fortissimo.Shared.Dateianhaenge.DateianhangDto>());
            if (anfrage.Method != HttpMethod.Get) return Antwort(Stuecke.First());
            if (pfad.EndsWith("musikstuecke")) return Antwort(Stuecke);
            return Antwort(Stuecke.First());
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    private static MusikstueckDto Stueck() =>
        new(7, 4711L, "Alte Kameraden", "Carl Teike", "Hans Arrangeur", "Musikverlag Nord", 41, 53,
            true, 5, 4, "4/4", "B-Dur", new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc));

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler { Stuecke = [Stueck()] };
        Services.AddSingleton(ApiMit(handler));
    }

    /// SABOTAGE, gegen die die alte Fassung gruen blieb: in `Musikstuecke.razor.cs` die
    /// beiden Spalten vertauschen (`new("Genre", VortragsartText), new("Vortragsart",
    /// GenreText)`). Die alte Fassung suchte "Marsch" und "Konzert" nur IRGENDWO im Text der
    /// ganzen Zeile - nach dem Tausch stehen beide Woerter immer noch darin, und der Test
    /// blieb gruen. Genau das ist der Fehler, den man hier erwartet: zwei Ids, zwei
    /// Nachschlagewerke, dieselbe Struktur. Jetzt haengt jeder Wert an seiner Spalte,
    /// gebunden ueber `data-label`, das `MudTd` aus `Spalte.Titel` schreibt (nachgemessen
    /// am 2026-09-11).
    [Test]
    public void Zeigt_Genre_und_Vortragsart_als_Namen()
    {
        var cut = MitDialogen<Musikstuecke>();

        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        string Zelle(string titel) => cut.Find($"tbody td[data-label='{titel}']").TextContent.Trim();
        Assert.Multiple(() =>
        {
            Assert.That(Zelle("Genre"), Is.EqualTo("Marsch"));
            Assert.That(Zelle("Vortragsart"), Is.EqualTo("Konzert"));
        });
    }

    /// Die Vorlage zeigt in der Spalte den Arrangeur, wenn kein Komponist erfasst ist -
    /// bei Blasmusik ist oft nur der Bearbeiter bekannt.
    [Test]
    public void Ohne_Komponist_steht_der_Arrangeur_in_der_Spalte()
    {
        handler.Stuecke = [Stueck() with { Komponist = null }];

        var cut = MitDialogen<Musikstuecke>();

        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.That(cut.Find("tbody td[data-label='Komponist/Arrangeur']").TextContent.Trim(),
            Is.EqualTo("Hans Arrangeur"));
    }

    /// Die Suche muss alle sechs Felder der Vorlage treffen (musikstuecke/page.tsx:122),
    /// auch die beiden, deren Spalte vorgabeweise verborgen ist. "Musikverlag Nord" steht
    /// nur in der Verlagsspalte; ohne `ImmerSuchen` faende die Suche die Zeile nicht.
    [Test]
    public void Sucht_auch_ueber_Verlag_und_Arrangeur()
    {
        var cut = MitDialogen<Musikstuecke>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        // Die beiden Spalten sind wirklich verborgen - sonst prueft der Test nichts.
        var kopf = cut.FindAll("th").Select(t => t.TextContent.Trim()).ToList();
        Assert.That(kopf, Has.None.EqualTo("Verlag"));
        Assert.That(kopf, Has.None.EqualTo("Arrangeur"));

        cut.Find("input[type=search]").Input("Musikverlag Nord");
        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1));

        cut.Find("input[type=search]").Input("Hans Arrangeur");
        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1),
            "auch dann, wenn ein Komponist erfasst ist - die sichtbare Spalte zeigt dann IHN.");
    }

    /// Der Sortwert ist die Zahl, nicht ihre Anzeige - sonst stuende 10 vor 9.
    [Test]
    public void Sortiert_den_Schwierigkeitsgrad_numerisch()
    {
        handler.Stuecke =
        [
            Stueck() with { Id = 1, Titel = "Zehn", Schwierigkeitsgrad = 9 },
            Stueck() with { Id = 2, Titel = "Neun", Schwierigkeitsgrad = 10 },
        ];

        var cut = MitDialogen<Musikstuecke>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        cut.FindAll("button.fs-sortknopf").Single(b => b.TextContent == "Schwierigkeitsgrad").Click();

        cut.WaitForState(() => cut.FindAll("tbody tr")[0].TextContent.Contains("Zehn"));
        Assert.That(cut.FindAll("tbody tr")[1].TextContent, Does.Contain("Neun"));
    }

    /// Die Reihenfolge der Liste ist die Grundlage des Blaetterns auf der Detailseite -
    /// ohne Kennung merkte sich die Tabelle nichts und das Blaettern fiele jedes Mal auf
    /// den API-Ersatz zurueck.
    [Test]
    public void Merkt_sich_die_Reihenfolge_fuer_das_Blaettern()
    {
        handler.Stuecke = [Stueck() with { Id = 3 }, Stueck() with { Id = 8 }];
        var speicher = new Bausteine.ReihenfolgespeicherFake();
        Services.AddSingleton<Fortissimo.Web.Bausteine.IReihenfolgespeicher>(speicher);

        var cut = MitDialogen<Musikstuecke>();

        cut.WaitForState(() => speicher.Stand.ContainsKey("musikstuecke"));
        Assert.That(speicher.Stand["musikstuecke"], Is.EqualTo(new[] { 3, 8 }));
    }

    // -- Die Vorauswahl "Alle Stuecke" / "Im Repertoire" (v3.1.16) ----------------------

    /// Vorbelegt ist "Alle Stuecke" - der bisherige Zustand der Seite. Waere die
    /// Vorbelegung "Im Repertoire", saehe der Benutzer beim Oeffnen eine stillschweigend
    /// eingeschraenkte Menge und haette keinen Anhaltspunkt, dass etwas fehlt.
    [Test]
    public void Zeigt_beim_Oeffnen_alle_Stuecke()
    {
        handler.Stuecke = [Stueck() with { Id = 1, Repertoire = true },
                           Stueck() with { Id = 2, Titel = "Abgelegt", Repertoire = false }];

        var cut = MitDialogen<Musikstuecke>();

        cut.WaitForState(() => cut.FindAll("button.fs-filterschalter").Count == 2);
        var schalter = cut.FindAll("button.fs-filterschalter");
        Assert.Multiple(() =>
        {
            Assert.That(schalter[0].TextContent.Trim(), Does.StartWith("Alle Stücke"));
            Assert.That(schalter[0].GetAttribute("aria-pressed"), Is.EqualTo("true"));
            Assert.That(schalter[1].TextContent.Trim(), Does.StartWith("Im Repertoire"));
            Assert.That(schalter[1].GetAttribute("aria-pressed"), Is.EqualTo("false"));
            Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(2));
        });
    }

    /// Die eigentliche Zusage: "Im Repertoire" laesst nur die gekennzeichneten Stuecke
    /// stehen. Geprueft wird ueber den TITEL in der Zeile, nicht ueber die blosse Zahl der
    /// Zeilen - eine Filterung, die die falsche Haelfte behaelt, kaeme sonst durch.
    [Test]
    public void Im_Repertoire_zeigt_nur_die_gekennzeichneten_Stuecke()
    {
        handler.Stuecke = [Stueck() with { Id = 1, Titel = "Gespielt", Repertoire = true },
                           Stueck() with { Id = 2, Titel = "Abgelegt", Repertoire = false }];
        var cut = MitDialogen<Musikstuecke>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        cut.FindAll("button.fs-filterschalter")[1].Click();

        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("tbody td[data-label='Titel']").TextContent.Trim(), Is.EqualTo("Gespielt"));
            Assert.That(cut.FindAll("button.fs-filterschalter")[1].GetAttribute("aria-pressed"), Is.EqualTo("true"));
        });
    }

    /// Die Zahl am Schalter ersetzt das Durchklicken auf der Suche nach der Gruppengroesse -
    /// und sie steht an BEIDEN Schaltern gleichzeitig, also auch an dem, der gerade nicht
    /// gewaehlt ist.
    [Test]
    public void Jeder_Schalter_traegt_die_Zahl_seiner_Gruppe()
    {
        handler.Stuecke = [Stueck() with { Id = 1, Repertoire = true },
                           Stueck() with { Id = 2, Repertoire = true },
                           Stueck() with { Id = 3, Repertoire = false }];

        var cut = MitDialogen<Musikstuecke>();

        cut.WaitForState(() => cut.FindAll("button.fs-filterschalter").Count == 2);
        var zahlen = cut.FindAll("button.fs-filterschalter .fs-filterzahl")
            .Select(z => z.TextContent.Trim()).ToList();
        Assert.That(zahlen, Is.EqualTo(new[] { "3", "2" }));
    }

    /// Ein Archiv ohne Repertoire ist etwas anderes als ein leeres Archiv - der Satz an der
    /// Stelle der Zeilen muss das sagen, sonst sucht jemand den Fehler beim Laden.
    [Test]
    public void Ohne_Repertoire_steht_ein_eigener_Satz_da()
    {
        handler.Stuecke = [Stueck() with { Id = 1, Repertoire = false }];
        var cut = MitDialogen<Musikstuecke>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.FindAll("button.fs-filterschalter")[1].Click();

        cut.WaitForState(() => cut.Markup.Contains("Repertoire gekennzeichnet"));
        Assert.That(cut.Markup, Does.Not.Contain("Noch keine Musikstücke angelegt."));
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = MitDialogen<Musikstuecke>();

        cut.WaitForState(() => cut.Markup.Contains("Die Daten konnten nicht geladen werden."));
        Assert.Pass();
    }
    // -- Die Vorauswahl ueberlebt den Ausflug ins Formular (Nutzer am 2026-09-20) -------
    //
    // Dieselbe Mechanik wie der Kategoriefilter auf /dateien und der Mitgliedsstatus auf
    // /mitglieder: Die Tabelle merkt den Wert als Zeichenkette, deuten muss ihn die Seite.
    // Zwei Zusicherungen, eine je Richtung - eine allein bliebe gruen, wenn die andere
    // fehlte.

    [Test]
    public void Die_gewaehlte_Vorauswahl_wird_gemerkt()
    {
        handler.Stuecke = [Stueck() with { Id = 1, Repertoire = true },
                           Stueck() with { Id = 2, Titel = "Abgelegt", Repertoire = false }];
        var speicher = new Bausteine.ListenstandspeicherFake();
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);

        var cut = MitDialogen<Musikstuecke>();
        cut.WaitForState(() => cut.FindAll("button.fs-filterschalter").Count == 2);

        cut.FindAll("button.fs-filterschalter")[1].Click();

        cut.WaitForAssertion(() =>
            Assert.That(speicher.Lade("musikstuecke").Result.Vorauswahl, Is.EqualTo("Repertoire")));
    }

    [Test]
    public void Die_gemerkte_Vorauswahl_grenzt_die_Liste_beim_Wiederkommen_ein()
    {
        handler.Stuecke = [Stueck() with { Id = 1, Titel = "Dabei", Repertoire = true },
                           Stueck() with { Id = 2, Titel = "Abgelegt", Repertoire = false }];
        var speicher = new Bausteine.ListenstandspeicherFake();
        speicher.Setze("musikstuecke", new Fortissimo.Web.Bausteine.Listenstand(Vorauswahl: "Repertoire"));
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);

        var cut = MitDialogen<Musikstuecke>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("Dabei"));
            // Und der Schalter zeigt es auch an - sonst staende die Liste eingegrenzt da,
            // ohne dass man saehe, wonach.
            Assert.That(cut.FindAll("button.fs-filterschalter")[1].GetAttribute("aria-pressed"),
                        Is.EqualTo("true"));
        });
    }

    /// Ein Rest aus einer frueheren Fassung darf die Liste nicht umreissen: Aus einem
    /// unlesbaren Wert wird die Vorbelegung "Alle Stuecke".
    [Test]
    public void Ein_unbrauchbarer_gemerkter_Wert_zeigt_wieder_alle_Stuecke()
    {
        handler.Stuecke = [Stueck() with { Id = 1, Repertoire = true },
                           Stueck() with { Id = 2, Titel = "Abgelegt", Repertoire = false }];
        var speicher = new Bausteine.ListenstandspeicherFake();
        speicher.Setze("musikstuecke", new Fortissimo.Web.Bausteine.Listenstand(Vorauswahl: "Kaese"));
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);

        var cut = MitDialogen<Musikstuecke>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(2)));
    }
}
