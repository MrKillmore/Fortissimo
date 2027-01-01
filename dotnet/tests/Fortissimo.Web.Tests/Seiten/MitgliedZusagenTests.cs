using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Zusagen;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class MitgliedZusagenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<ZusageMitTerminDto> Zusagen { get; set; } = [];
        public HttpStatusCode AnwesenheitStatus { get; set; } = HttpStatusCode.OK;
        public HttpStatusCode StatusAntwort { get; set; } = HttpStatusCode.OK;
        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));
            if (anfrage.RequestUri!.AbsolutePath.Contains("/anwesenheit/"))
                return new HttpResponseMessage(AnwesenheitStatus)
                {
                    Content = JsonContent.Create(new { success = true }, options: JsonVertrag.Optionen),
                };
            if (anfrage.Method == HttpMethod.Get)
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(Zusagen, options: JsonVertrag.Optionen),
                };
            return new HttpResponseMessage(StatusAntwort)
            {
                Content = JsonContent.Create(new ZusageDto(1, 90, 4, "uuid", ZusageStatus.ZUGESAGT),
                    options: JsonVertrag.Optionen),
            };
        }
    }

    private static ZusageMitTerminDto Zusage(int id, int jahr, string bezeichnung,
        ZusageStatus status = ZusageStatus.OFFEN, bool anwesend = false) =>
        new(id, 90 + id, status, anwesend,
            new ZusageTerminInfoDto(90 + id, bezeichnung, new DateTime(jahr, 6, 14, 0, 0, 0, DateTimeKind.Utc),
                TerminStatus.DURCHGEFUEHRT, "Umzug"));

    private ApiHandler handler = null!;
    private static int LaufendesJahr => DateTime.UtcNow.Year;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    /// Nur der MudDialogProvider, KEIN MudPopoverProvider: Die Klapplisten-Tests unten
    /// rendern sich ihren eigenen als eigene Wurzel, und ein zweiter Provider im selben
    /// BunitContext wirft ("There is already a subscriber to the content with the given
    /// section ID 'mud-overlay-to-popover-provider'"). Wortgleich zu
    /// InstrumentenzuordnungenTests und ErziehungsberechtigteTests.
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Liste() =>
        Render(b =>
        {
            b.OpenComponent<MudDialogProvider>(0);
            b.CloseComponent();
            b.OpenComponent<MitgliedZusagen>(1);
            b.AddAttribute(2, nameof(MitgliedZusagen.MitgliedId), 4);
            b.CloseComponent();
        });

    /// Voreingestellt ist das laufende Jahr - weder die Zusage von 2019 noch die aus dem
    /// NAECHSTEN Jahr darf erscheinen.
    ///
    /// SABOTAGE, gegen die eine schwaechere Fixture gruen bliebe: in
    /// `MitgliedZusagen.Laden()` ergaenzen
    /// `if (zusagen.Count > 0) jahr = zusagen.Max(z => z.Termin.Datum.Year);`.
    /// Mit einer Fixture aus laufendem Jahr + 2019 waere das laufende Jahr zugleich das
    /// JUENGSTE mit Daten - "Voreinstellung = laufendes Jahr" und "Voreinstellung =
    /// juengstes Jahr mit Zusagen" waeren nicht zu unterscheiden. Die Zusage in
    /// `LaufendesJahr + 1` trennt beides: Ein Termin im naechsten Jahr ist der Normalfall
    /// (Auftritte werden Monate vorher zugesagt), und die Vorlage stellt ausdruecklich auf
    /// das laufende Jahr, auch wenn es leer waere (MitgliedZusagenListe.tsx:48-54).
    [Test]
    public void Zeigt_vorgabeweise_das_laufende_Jahr()
    {
        handler.Zusagen =
        [
            Zusage(1, LaufendesJahr, "Schützenfest"),
            Zusage(2, 2019, "Altes Fest"),
            Zusage(3, LaufendesJahr + 1, "Künftiges Fest"),
        ];

        var cut = Liste();

        cut.WaitForState(() => cut.FindAll("tbody tr").Count > 0);
        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1));
        Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("Schützenfest"));
    }

    /// Die Jahresauswahl enthaelt die Jahre mit Zusagen UND das laufende, auch wenn es leer
    /// ist - sonst waere die Voreinstellung nicht waehlbar. Absteigend, juengstes zuerst.
    [Test]
    public void Die_Jahresauswahl_enthaelt_das_laufende_Jahr_auch_ohne_Zusagen()
    {
        handler.Zusagen = [Zusage(2, 2019, "Altes Fest"), Zusage(3, 2021, "Mittleres Fest")];
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("input[name=jahr]").Count == 1);

        // Der GEWAEHLTE Wert ist das laufende Jahr, obwohl es hier gar keine Zusagen hat -
        // ohne diese Zeile pruefte der Test nur den Inhalt der Klappliste, nicht die
        // Voreinstellung (zweite Haelfte von S2-5).
        Assert.That(cut.Find("input[name=jahr]").GetAttribute("value"),
            Is.EqualTo(LaufendesJahr.ToString()));

        cut.Find("input[name=jahr]").Input("  ");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(klappliste.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim()),
            Is.EqualTo(new[] { LaufendesJahr.ToString(), "2021", "2019" }));
    }

    /// Die Statuswerte stehen deutsch in der Zelle, nicht als Enum-Name - und zwar in einem
    /// Bedienelement, das sie aendert (Spalte&lt;T&gt;.Inhalt).
    [Test]
    public void Der_Zusagestatus_laesst_sich_in_der_Zeile_aendern()
    {
        handler.Zusagen = [Zusage(1, LaufendesJahr, "Schützenfest")];
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.Find("tbody input[name=zusagestatus-1]").Input("Zugesagt");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        var patch = handler.Anfragen.Last(a => a.V == HttpMethod.Patch);
        Assert.That(patch.A, Is.EqualTo("/api/zusagen/1"));
        Assert.That(patch.R, Does.Contain("\"status\":\"ZUGESAGT\""));
    }

    /// Vorbedingung fuer die beiden Anwesenheitstests: `MudCheckBox&lt;bool&gt;` schreibt in
    /// diesem Aufbau wirklich ein `checked`-ATTRIBUT, wenn `Value` true ist, und laesst es
    /// weg, wenn false. Ohne diese Zusicherung waeren die beiden Tests darunter wertlos -
    /// schriebe MudBlazor stattdessen nur eine CSS-Klasse ans Symbol, traefe
    /// `HasAttribute("checked")` niemals zu und `!HasAttribute(...)` immer.
    ///
    /// Nachgemessen am 2026-09-11 gegen MudBlazor 9.9 in genau diesem Aufbau:
    /// `&lt;input type="checkbox" class="mud-checkbox-input" checked&gt;` bei true,
    /// dasselbe ohne `checked` bei false. Der Test haelt das fest, damit ein
    /// MudBlazor-Wechsel es nicht stillschweigend umdreht.
    [Test]
    public void Das_Anwesenheitskaestchen_traegt_checked_genau_dann_wenn_anwesend()
    {
        handler.Zusagen =
        [
            Zusage(1, LaufendesJahr, "Schützenfest", anwesend: true),
            Zusage(2, LaufendesJahr, "Maifeier", anwesend: false),
        ];
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        var kaesten = cut.FindAll("tbody input[type=checkbox]");
        Assert.Multiple(() =>
        {
            Assert.That(kaesten, Has.Count.EqualTo(2));
            Assert.That(kaesten[0].HasAttribute("checked"), Is.True);
            Assert.That(kaesten[1].HasAttribute("checked"), Is.False);
        });
    }

    /// Die Fixture steht auf anwesend=true und der Klick nimmt den Haken WEG - so
    /// unterscheiden sich Anfangs- und Endzustand, und der Erfolgsfall ist mitgeprueft.
    [Test]
    public void Die_Anwesenheit_geht_an_den_Einzel_Endpunkt()
    {
        handler.Zusagen = [Zusage(1, LaufendesJahr, "Schützenfest", anwesend: true)];
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.Find("tbody input[type=checkbox]").Change(false);

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Put));
        var put = handler.Anfragen.Last(a => a.V == HttpMethod.Put);
        Assert.That(put.A, Is.EqualTo("/api/termine/91/anwesenheit/4"));
        Assert.That(put.R, Does.Contain("\"anwesend\":false"));
        // Im Erfolgsfall bleibt der Haken weg - die optimistische Anzeige wird NICHT
        // wieder zurueckgenommen. Ohne diese Zeile pruefte der Test nur die Anfrage.
        Assert.That(cut.Find("tbody input[type=checkbox]").HasAttribute("checked"), Is.False);
    }

    /// Optimistisch umschalten heisst: Bei einem Fehler muss der Haken zurueckspringen,
    /// sonst zeigte die Liste einen Stand, den der Server nicht hat.
    ///
    /// SABOTAGE, gegen die eine schwaechere Fassung gruen bliebe: in
    /// `MitgliedZusagen.AnwesenheitSetzen` BEIDE `Setze`-Aufrufe streichen (nur noch
    /// `try { await Api.AnwesenheitSetzen(...); } catch { Rueckmeldung.Fehler(...); }`).
    /// Das Kaestchen spraenge dann bei jedem Klick sofort zurueck und bliebe im Erfolgsfall
    /// FALSCH stehen - und beide Anwesenheitstests blieben gruen, staende ihre Fixture auf
    /// `anwesend: false`: Der Endzustand "kein checked", auf den gewartet wird, waere
    /// derselbe wie der Anfangszustand. "Optimistisch gesetzt und danach zurueckgenommen"
    /// und "nie optimistisch gesetzt" waeren nicht zu unterscheiden.
    ///
    /// So steht die Fixture auf `anwesend: true`, der Klick setzt auf false, und die
    /// Ruecknahme muss das `checked` WIEDERHERSTELLEN - ein Endzustand, der sich sowohl vom
    /// Zwischenzustand als auch von "nie etwas getan" unterscheidet.
    [Test]
    public void Ein_Fehler_bei_der_Anwesenheit_nimmt_den_Haken_zurueck()
    {
        handler.Zusagen = [Zusage(1, LaufendesJahr, "Schützenfest", anwesend: true)];
        handler.AnwesenheitStatus = HttpStatusCode.InternalServerError;
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.That(cut.Find("tbody input[type=checkbox]").HasAttribute("checked"), Is.True,
            "Anfangszustand: der Haken ist gesetzt.");

        cut.Find("tbody input[type=checkbox]").Change(false);

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Put));
        cut.WaitForState(() => cut.Find("tbody input[type=checkbox]").HasAttribute("checked"));
        Assert.That(cut.Find("tbody input[type=checkbox]").HasAttribute("checked"), Is.True,
            "nach dem Fehler steht der Haken wieder so, wie der Server ihn kennt.");
    }

    /// Gegenstueck zu `Ein_Fehler_bei_der_Anwesenheit_nimmt_den_Haken_zurueck` fuer den
    /// Nachbarhandler: Schlaegt der PATCH fehl, darf die Klappliste nicht den Wunsch des
    /// Benutzers zeigen, sondern muss auf den Stand zurueck, den der Server hat. Sonst
    /// widerspricht die Zelle der Fehlermeldung daneben, und beim naechsten Blick haelt
    /// jeder den falschen Wert fuer gespeichert (Befund B11 der Nachpruefung; gemessen:
    /// vorher "Offen", nachher "Zugesagt").
    ///
    /// Mitgeprueft ist die Fehlermeldung selbst: Eine Sabotage, die `Rueckmeldung.Fehler`
    /// ersatzlos streicht, blieb bis hierher ebenfalls gruen.
    [Test]
    public void Ein_Fehler_beim_Statuswechsel_nimmt_die_Klappliste_zurueck()
    {
        handler.Zusagen = [Zusage(1, LaufendesJahr, "Schützenfest")];
        handler.StatusAntwort = HttpStatusCode.InternalServerError;
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.That(cut.Find("tbody input[name=zusagestatus-1]").GetAttribute("value"), Is.EqualTo("Offen"),
            "Anfangszustand: die Zusage steht offen.");

        cut.Find("tbody input[name=zusagestatus-1]").Input("Zugesagt");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        Assert.Multiple(() =>
        {
            Assert.That(snackbar.ShownSnackbars.Select(s => s.Message?.ToString()),
                Has.Some.EqualTo("Die Zusage konnte nicht gespeichert werden."));
            Assert.That(cut.Find("tbody input[name=zusagestatus-1]").GetAttribute("value"), Is.EqualTo("Offen"),
                "nach dem Fehler steht in der Zelle, was der Server kennt.");
        });
    }

    /// Der Ausdruck bekommt Klartext, nicht das Bedienelement - `Text` ist genau dafuer da.
    [Test]
    public void Die_Statusspalten_tragen_ihren_Klartext_fuer_Suche_und_Ausdruck()
    {
        handler.Zusagen =
        [
            Zusage(1, LaufendesJahr, "Schützenfest", ZusageStatus.ZUGESAGT, anwesend: true),
            Zusage(2, LaufendesJahr, "Maifeier", ZusageStatus.ABGESAGT),
        ];
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        cut.Find("input[type=search]").Input("Abgesagt");

        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("Maifeier"));
    }

    [Test]
    public void Das_Loeschen_fragt_nach_und_schickt_dann_DELETE()
    {
        handler.Zusagen = [Zusage(1, LaufendesJahr, "Schützenfest")];
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.FindAll("button").First(b => b.TextContent.Contains("Löschen")).Click();

        cut.WaitForState(() => cut.FindAll("form.fs-rueckfrage").Count == 1);
        cut.Find("form.fs-rueckfrage").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Delete));
        Assert.That(handler.Anfragen.Last(a => a.V == HttpMethod.Delete).A, Is.EqualTo("/api/zusagen/1"));
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));
        var cut = Render<MitgliedZusagen>(p => p.Add(s => s.MitgliedId, 4));

        cut.WaitForState(() => cut.Markup.Contains("Die Daten konnten nicht geladen werden."));
        Assert.Pass();
    }
    // -- Das Jahr ueberlebt den Ausflug ins Formular (Nutzer am 2026-09-20) ------------
    //
    // Dieselbe Mechanik wie auf /dateien und /musikstuecke. **Nur ein waehlbares Jahr wird
    // uebernommen**: Ein Jahr ohne Zusagen filterte die Liste leer, und das Auswahlfeld
    // daneben zeigte einen Wert, den es in seiner Klappliste gar nicht gibt.

    [Test]
    public void Das_gewaehlte_Jahr_wird_gemerkt()
    {
        handler.Zusagen = [Zusage(1, LaufendesJahr, "Schützenfest"), Zusage(2, 2019, "Altes Fest")];
        var speicher = new Bausteine.ListenstandspeicherFake();
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);

        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        var feld = cut.FindComponents<Fortissimo.Web.Bausteine.Auswahlfeld>()
            .Single(f => f.Instance.Name == "jahr");
        cut.InvokeAsync(() => feld.Instance.WertChanged.InvokeAsync(2019)).Wait();

        cut.WaitForAssertion(() =>
            Assert.That(speicher.Lade("mitglied-zusagen").Result.Vorauswahl, Is.EqualTo("2019")));
    }

    [Test]
    public void Das_gemerkte_Jahr_grenzt_die_Liste_beim_Wiederkommen_ein()
    {
        handler.Zusagen = [Zusage(1, LaufendesJahr, "Schützenfest"), Zusage(2, 2019, "Altes Fest")];
        var speicher = new Bausteine.ListenstandspeicherFake();
        speicher.Setze("mitglied-zusagen", new Fortissimo.Web.Bausteine.Listenstand(Vorauswahl: "2019"));
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);

        var cut = Liste();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("Altes Fest"));
            Assert.That(cut.Find("input[name=jahr]").GetAttribute("value"), Is.EqualTo("2019"));
        });
    }

    /// Ein Jahr, das die Klappliste gar nicht anbietet, wird uebergangen - sonst staende
    /// die Liste leer da, und das Feld zeigte ein Jahr, das man nicht zurueckwaehlen kann.
    [TestCase("Kaese")]
    [TestCase("1998")]
    public void Ein_unbrauchbares_gemerktes_Jahr_bleibt_beim_laufenden(string gemerkt)
    {
        handler.Zusagen = [Zusage(1, LaufendesJahr, "Schützenfest"), Zusage(2, 2019, "Altes Fest")];
        var speicher = new Bausteine.ListenstandspeicherFake();
        speicher.Setze("mitglied-zusagen", new Fortissimo.Web.Bausteine.Listenstand(Vorauswahl: gemerkt));
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);

        var cut = Liste();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("Schützenfest"));
    }
}
