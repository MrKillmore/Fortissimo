using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Protokoll;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Gegen die echte `Api`-Klasse ueber einem gefakten HttpMessageHandler, nicht gegen eine
/// Attrappe der Klasse selbst - ein echter Roundtrip durch JsonVertrag deckt eine falsche
/// Feldzuordnung eher auf (wortgleiche Begruendung wie in TermineTests).
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ProtokollTests : SeitenTestBasis
{
    /// Beantwortet `GET protokoll` mit dem hinterlegten Stand und merkt sich jede
    /// angefragte Adresse - so laesst sich pruefen, dass ein Filterklick tatsaechlich neu
    /// laedt und dabei den Filter mitschickt.
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<ProtokollEintragDto> Eintraege { get; set; } = [];
        public List<string> Abfragen { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            Abfragen.Add(anfrage.RequestUri!.PathAndQuery);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(Eintraege, options: JsonVertrag.Optionen),
            });
        }
    }

    private ApiHandler handler = null!;

    private static ProtokollEintragDto Eintrag(
        int id = 1,
        ProtokollStufe stufe = ProtokollStufe.INFO,
        ProtokollBereich bereich = ProtokollBereich.ANMELDUNG,
        string text = "Anmeldung erfolgreich",
        string? details = null,
        string? benutzer = "admin@fortissimo.local") =>
        new(id, new DateTime(2026, 9, 11, 8, 30, 0, DateTimeKind.Utc), stufe, bereich, text, details, benutzer);

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    [Test]
    public void Zeigt_die_Eintraege_mit_deutschen_Beschriftungen()
    {
        handler.Eintraege = [Eintrag(stufe: ProtokollStufe.WARNUNG, bereich: ProtokollBereich.MAIL, text: "Versand fehlgeschlagen")];

        var cut = Render<Protokoll>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        var zeile = cut.Find("tbody tr").TextContent;
        Assert.That(zeile, Does.Contain("Warnung"), "Die Stufe steht englisch statt deutsch in der Tabelle.");
        Assert.That(zeile, Does.Contain("E-Mail"), "Der Bereich MAIL muss als E-Mail erscheinen.");
        Assert.That(zeile, Does.Contain("11.09.2026, 10:30"), "Der Zeitpunkt wird nicht nach Europe/Berlin umgerechnet.");
    }

    /// Alle DTO-Felder stehen als Zusatzspalte zur Verfuegung (globale Vorgabe), aber der
    /// lange Rumpf soll die Liste nicht sprengen - in voller Laenge steht er im Dialog.
    [Test]
    public void Die_Spalte_Details_ist_vorgabeweise_verborgen()
    {
        handler.Eintraege = [Eintrag(details: "{\"stack\":\"…\"}")];

        var cut = Render<Protokoll>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.That(cut.FindAll("th").Select(t => t.TextContent.Trim()), Does.Not.Contain("Details"));
        Assert.That(cut.Markup, Does.Not.Contain("stack"));
    }

    [Test]
    public void Beim_ersten_Laden_geht_kein_Filter_mit()
    {
        Render<Protokoll>();

        Assert.That(handler.Abfragen, Is.EqualTo(new[] { "/api/protokoll?limit=500" }));
    }

    [Test]
    public void Ein_Klick_auf_Warnung_laedt_mit_Filter_neu()
    {
        var cut = Render<Protokoll>();

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Warnung").Click();

        cut.WaitForAssertion(() => Assert.That(handler.Abfragen, Has.Count.EqualTo(2)));
        Assert.That(handler.Abfragen[1], Is.EqualTo("/api/protokoll?limit=500&stufe=WARNUNG"));
    }

    /// Die Suche laeuft ueber den Server, nicht in der Tabelle: Nach einem Ausnahmetyp zu
    /// suchen ist der Hauptzweck dieser Seite, und der steht in den Details - einer Spalte,
    /// die die Tabelle vorgabeweise ausblendet und deshalb auch nicht durchsuchen wuerde.
    /// Immediate ist am Suchfeld bewusst nicht gesetzt: ValueChanged feuert beim Verlassen
    /// des Feldes oder mit der Eingabetaste, nicht bei jedem Tastendruck - sonst waere jeder
    /// Buchstabe eine Serveranfrage.
    [Test]
    public void Die_Suche_geht_an_den_Server()
    {
        var cut = Render<Protokoll>();

        cut.Find("input[type=search]").Change("Smtp");

        cut.WaitForAssertion(() => Assert.That(handler.Abfragen, Has.Count.EqualTo(2)));
        Assert.That(handler.Abfragen[1], Is.EqualTo("/api/protokoll?limit=500&suche=Smtp"));
    }

    /// Genau ein Suchfeld auf der Seite - das der Seite. Zwei uebereinander (eines fuer den
    /// Server, eines fuer die geladenen Zeilen) waeren schlimmer als eine unvollstaendige
    /// Suche. Deshalb traegt die Tabelle hier OhneSuchfeld.
    [Test]
    public void Es_gibt_genau_ein_Suchfeld()
    {
        handler.Eintraege = [Eintrag()];

        var cut = Render<Protokoll>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.That(cut.FindAll("input[type=search]"), Has.Count.EqualTo(1));
    }

    /// Zustand nicht allein ueber Farbe: Der gewaehlte Filter meldet sich ueber
    /// aria-pressed, nicht nur ueber die Fuellung des Knopfes.
    [Test]
    public void Der_gewaehlte_Filter_traegt_aria_pressed()
    {
        var cut = Render<Protokoll>();

        Assert.That(cut.FindAll("button").Single(b => b.TextContent.Trim() == "Alle Stufen")
            .GetAttribute("aria-pressed"), Is.EqualTo("true"));
        Assert.That(cut.FindAll("button").Single(b => b.TextContent.Trim() == "Fehler")
            .GetAttribute("aria-pressed"), Is.EqualTo("false"));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Fehler").Click();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("button").Single(b => b.TextContent.Trim() == "Fehler")
            .GetAttribute("aria-pressed"), Is.EqualTo("true")));
    }

    /// <summary>
    /// Die Sackgasse, die der Umbau von v3.1.16 beinahe eingebaut haette: Seither steht die
    /// Filterzeile in der Werkzeugleiste der TABELLE. Haette der Ladezustand weiterhin sein
    /// `Leer` an der - vom Server bereits gefilterten - Liste, traete bei null Treffern ein
    /// blosser Satz an die Stelle der Tabelle, und mit ihr verschwaende die Leiste: Wer auf
    /// "Fehler" filtert und nichts findet, kaeme aus der Auswahl nicht mehr heraus.
    ///
    /// GEGENPROBE DURCH AUSBAU: In `Protokoll.razor` das `Leer="@(eintraege.Count == 0)"`
    /// samt `LeerText` an den Ladezustand zuruecknehmen - dieser Test wird rot, weil dann
    /// weder Knoepfe noch Suchfeld im Markup stehen.
    /// </summary>
    [Test]
    public void Ohne_Treffer_bleibt_die_Filterzeile_bedienbar()
    {
        handler.Eintraege = [];

        var cut = Render<Protokoll>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Keine Einträge in dieser Auswahl.")));
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("button").Any(b => b.TextContent.Trim() == "Alle Stufen"), Is.True,
                "Ohne die Stufenknoepfe fuehrt aus einer leeren Auswahl kein Weg zurueck.");
            Assert.That(cut.FindAll("input[type=search]"), Has.Count.EqualTo(1),
                "Auch das Suchfeld muss stehen bleiben - sonst laesst sich der Suchtext nicht loeschen.");
        });
    }

    /// Die vom Nutzer vorgegebene Reihenfolge in der Leiste: Suche ganz links, dann die
    /// Stufen, dann die Bereiche (2026-09-16). Geprueft ueber die Reihenfolge im DOM, nicht
    /// ueber blosses Vorhandensein - vertauscht man zwei Bloecke, bleibt alles "da".
    [Test]
    public void Die_Leiste_steht_in_der_vorgegebenen_Reihenfolge()
    {
        var cut = Render<Protokoll>();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));

        var markup = cut.Markup;
        var suche = markup.IndexOf("type=\"search\"", StringComparison.Ordinal);
        var stufen = markup.IndexOf("Alle Stufen", StringComparison.Ordinal);
        var bereiche = markup.IndexOf("Alle Bereiche", StringComparison.Ordinal);
        Assert.Multiple(() =>
        {
            Assert.That(suche, Is.GreaterThan(-1).And.LessThan(stufen), "Die Suche steht ganz links.");
            Assert.That(stufen, Is.LessThan(bereiche), "Die Stufen stehen vor den Bereichen.");
        });
    }

    /// Lehre 1 aus Plan 3: Ein Netzwerkfehler ist kein ApiFehler und liefe an einem
    /// engeren Fang vorbei - es gibt im Projekt kein <ErrorBoundary>, die Seite risse ab.
    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = Render<Protokoll>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden.")));
    }

    [Test]
    public void Bei_voller_Ausbeute_steht_der_Hinweis_auf_die_Eingrenzung()
    {
        handler.Eintraege = Enumerable.Range(1, 500).Select(i => Eintrag(i)).ToList();

        var cut = Render<Protokoll>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("nur die neuesten 500 Einträge")));
    }

    [Test]
    public void Unterhalb_der_Grenze_steht_der_Hinweis_nicht()
    {
        handler.Eintraege = [Eintrag()];

        var cut = Render<Protokoll>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.That(cut.Markup, Does.Not.Contain("nur die neuesten"));
    }
}
