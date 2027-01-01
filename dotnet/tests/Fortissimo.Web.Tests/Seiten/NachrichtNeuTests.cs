using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mein;
using Fortissimo.Web.Seiten.Mein;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Gegen einen Fake-Api (echte `Api`-Klasse, gefaketer HttpMessageHandler) statt gegen
/// eine Attrappe der Klasse selbst - siehe Begruendung in TermineTests.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class NachrichtNeuTests : SeitenTestBasis
{
    /// Beantwortet `GET mein/verzeichnis` mit dem hinterlegten Stand und `POST
    /// mein/nachrichten` mit 201 - mehr braucht keiner der vier Faelle dieser Seite.
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<MeinVerzeichnisEintragDto> Verzeichnis { get; set; } = [];
        public CreateMeineNachrichtDto? Gesendet { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;

            if (anfrage.Method == HttpMethod.Get && pfad.EndsWith("mein/verzeichnis"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(Verzeichnis, options: JsonVertrag.Optionen),
                };
            }

            if (anfrage.Method == HttpMethod.Post && pfad.EndsWith("mein/nachrichten"))
            {
                Gesendet = await anfrage.Content!.ReadFromJsonAsync<CreateMeineNachrichtDto>(JsonVertrag.Optionen, ct);
                var antwort = new MeineGesendeteNachrichtDto(
                    1, Gesendet!.Betreff, Gesendet.Text, Gesendet.Kanaele, null, DateTime.UtcNow);
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = JsonContent.Create(antwort, options: JsonVertrag.Optionen),
                };
            }

            throw new InvalidOperationException($"Unerwartete Anfrage im Test: {anfrage.Method} {anfrage.RequestUri}");
        }
    }

    private ApiHandler handler = null!;

    private static readonly List<MeinVerzeichnisEintragDto> Drei =
    [
        new(1, "Anna", "Ahrens", new MeinVerzeichnisRegisterDto("Flöte")),
        new(2, "Bert", "Bauer", new MeinVerzeichnisRegisterDto("Trommel")),
        new(3, "Clara", "Cordes", null),
    ];

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler { Verzeichnis = Drei };
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<NachrichtNeu> Gerendert()
    {
        var cut = Render<NachrichtNeu>();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(3)));
        return cut;
    }

    private static void Klicke(IRenderedComponent<NachrichtNeu> cut, string beschriftung) =>
        cut.FindAll("button").First(b => b.TextContent.Trim() == beschriftung).Click();

    private static void Ausfuellen(IRenderedComponent<NachrichtNeu> cut)
    {
        cut.Find("input[type=text]").Change("Betreff");
        cut.Find("textarea").Change("Text");
    }

    /// Ohne Empfaenger darf nicht gesendet werden - der Server lehnt es ohnehin ab, aber
    /// eine Fehlermeldung nach dem Absenden ist die schlechtere Antwort.
    [Test]
    public void Sperrt_das_Senden_ohne_Empfaenger()
    {
        var cut = Gerendert();
        Ausfuellen(cut);

        var senden = cut.FindAll("button").First(b => b.TextContent.Trim() == "Senden");

        Assert.That(senden.HasAttribute("disabled"), Is.True);
    }

    /// Die Suche filtert ueber Vorname, Nachname und Register zugleich.
    [Test]
    public void Sucht_im_Verzeichnis_ueber_Name_und_Register()
    {
        var cut = Gerendert();
        var suche = cut.Find("input[type=search]");

        suche.Input("Bert"); // Vorname
        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1));
        Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("Bauer"));

        suche.Input("Flöte"); // Register
        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1));
        Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("Ahrens"));
    }

    /// "Alle" waehlt das **ganze** Verzeichnis, nicht nur die gerade gefilterten - sonst
    /// verschickt jemand an drei Leute, weil noch ein Suchbegriff im Feld stand.
    [Test]
    public void Waehlt_mit_Alle_das_ganze_Verzeichnis_auch_bei_aktiver_Suche()
    {
        var cut = Gerendert();

        cut.Find("input[type=search]").Input("Ahrens");
        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1), "Die Suche muss vor dem Klick greifen.");

        Klicke(cut, "Alle");

        Assert.That(cut.Markup, Does.Contain("Empfänger (3)"));
    }

    /// Ohne Haken geht die Nachricht nur ins Postfach (PUSH), mit Haken zusaetzlich per
    /// E-Mail - genau diese beiden Kanalmengen kennt der Server.
    [TestCase(false, new[] { NachrichtKanal.PUSH })]
    [TestCase(true, new[] { NachrichtKanal.PUSH, NachrichtKanal.EMAIL })]
    public async Task Setzt_die_Kanaele_nach_der_Auswahl(bool perEmail, NachrichtKanal[] erwartet)
    {
        var cut = Gerendert();
        Ausfuellen(cut);
        cut.FindAll("tbody input[type=checkbox]")[0].Change(true);

        if (perEmail) cut.Find("input[type=checkbox]").Change(true);

        cut.Find("form").Submit();

        await cut.WaitForAssertionAsync(() => Assert.That(handler.Gesendet, Is.Not.Null));
        Assert.That(handler.Gesendet!.Kanaele, Is.EqualTo(erwartet));
    }

    /// Ein Netzwerkfehler (keine abgeschlossene Antwort, also kein `ApiFehler`) darf die
    /// Seite nicht umreissen - Korrekturrunde 1: `Laden()` fing bislang nur `ApiFehler`,
    /// siehe `MitgliedLayoutTests` fuer denselben Fall in Aufgabe 4.
    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden_des_Verzeichnisses()
    {
        // Ueberschreibt die Setup-Registrierung - die letzte Registrierung gewinnt.
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = Render<NachrichtNeu>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden.")));
    }

    /// Regressionsschutz fuer die MudTable-Referenzgleichheits-Falle (siehe Bericht,
    /// Abschnitt "Gefundener und behobener Fehler"): `MudTable.SelectedItems` prueft beim
    /// Setzen nur Referenzgleichheit und loest sonst bei jedem Rendern erneut
    /// `SelectedItemsChanged` aus - eine Endlosschleife, wenn `SetzeAuswahl` die gemeldete
    /// Menge kopiert statt sie zu uebernehmen.
    ///
    /// Bewusst **ohne** ein zweites Rendern der Seite: schon der erste Versuch, diesen
    /// Test ueber `Tabelle.AuswahlChanged.InvokeAsync(...)` zu fuehren (was einen
    /// anschliessenden Render von `NachrichtNeu` ausloest und die neue `Auswahl`-Referenz
    /// erneut an `MudTable.SelectedItems` durchreicht), ist bei einer probeweise
    /// wiedereingefuehrten Kopie tatsaechlich haengen geblieben - dieselbe Endlosschleife,
    /// nur programmatisch statt per Klick ausgeloest (siehe Bericht). Ein Test, der selbst
    /// haengen kann, ist kein Regressionsschutz. Deshalb hier ein reiner C#-Aufruf per
    /// Reflexion direkt auf der Komponenteninstanz - `AuswahlGeaendert` mutiert nur Felder,
    /// ohne ueber `EventCallback`/den Renderer zu laufen, es entsteht kein zweiter Render
    /// und `MudTable` wird nie beruehrt. Faellt die Kopie zurueck, schlaegt die folgende
    /// `Assert.That` schlicht fehl - kein Hang.
    [Test]
    public void Reicht_die_gemeldete_Auswahl_referenzgleich_weiter()
    {
        var cut = Gerendert();
        var gemeldet = new HashSet<MeinVerzeichnisEintragDto> { Drei[0] };

        var methode = typeof(NachrichtNeu).GetMethod("AuswahlGeaendert", BindingFlags.NonPublic | BindingFlags.Instance)!;
        ((Task)methode.Invoke(cut.Instance, [gemeldet])!).GetAwaiter().GetResult();

        var feld = typeof(NachrichtNeu).GetField("auswahl", BindingFlags.NonPublic | BindingFlags.Instance)!;
        Assert.That(feld.GetValue(cut.Instance), Is.SameAs(gemeldet));
    }
}
