using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Musikstuecke;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

/// Befund B4 der Nachpruefung von 4c: Der gesamte Anlege-Pfad war ungeprueft. Die Sabotage
/// `Titel = "SABOTAGE"` im POST-Rumpf **und** ein falsches Sprungziel nach dem Anlegen
/// liessen 272 von 272 Tests gruen. Diese Klasse deckt beides ab - die abgeschickten
/// Nutzdaten und das Sprungziel - und dazu den bis dahin stumm verschluckten Ladefehler der
/// beiden Auswahlfelder (Befund B3).
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class MusikstueckNeuTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        /// Gesetzt heisst: Die Stammdaten-Endpunkte antworten mit diesem Stand statt mit
        /// Werten - fuer den Ladefehler der beiden Auswahlfelder.
        public HttpStatusCode? StammdatenFehler { get; set; }

        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];

        /// Die Id, die der Server dem neuen Datensatz gibt - das Sprungziel muss genau diese
        /// tragen, nicht etwa die des ersten Listeneintrags.
        public int NeueId { get; set; } = 12;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));
            var pfad = anfrage.RequestUri!.AbsolutePath;

            if (pfad.Contains("/stammdaten/"))
            {
                if (StammdatenFehler is { } stand)
                    return new HttpResponseMessage(stand)
                    {
                        Content = JsonContent.Create(
                            new { statusCode = (int)stand, message = "Stammdaten nicht erreichbar", error = "Server Error" },
                            options: JsonVertrag.Optionen),
                    };
                if (pfad.Contains("notengattungen"))
                    return Antwort(new List<StammdatenWertDto> { new(41, 7, "Polka", 10, true), new(42, 7, "Choral", 20, true) });
                return Antwort(new List<StammdatenWertDto> { new(52, 8, "Konzert", 10, true), new(53, 8, "Marsch", 20, true) });
            }

            return Antwort(new MusikstueckDto(NeueId, null, "Fliegermarsch", null, null, null, null, 53,
                false, null, null, null, null, new DateTime(2026, 3, 1, 8, 0, 0, DateTimeKind.Utc)));
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite() => MitDialogen<MusikstueckNeu>();

    /// Der Klappweg ueber den MudPopoverProvider, den `MitDialogen` mitrendert: tippen,
    /// warten, den Eintrag klicken. Ein direktes Setzen des Feldwerts umginge genau die
    /// Verdrahtung, die hier unter Pruefung steht.
    private static void Waehle(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut, string feld, string text)
    {
        cut.Find($"input[name={feld}]").Input(text);
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);
        cut.FindAll("div.mud-list-item").First().Click();
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count == 0);
    }

    [Test]
    public void Legt_das_Musikstueck_mit_den_eingegebenen_Werten_an()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-musikstueck").Count == 1);

        cut.Find("input[name=titel]").Change("Fliegermarsch");
        cut.Find("input[name=komponist]").Change("Hermann Dostal");
        cut.Find("input[name=taktart]").Change("2/4");
        cut.Find("input[name=schwierigkeitsgrad]").Change("3");
        // "Marsch" ist der ZWEITE Eintrag beider Listen - ein Griff in die falsche Liste
        // oder ein vertauschtes Feld faellt damit auf.
        Waehle(cut, "genre", "Choral");
        Waehle(cut, "vortragsart", "Marsch");

        cut.WaitForState(() => !cut.Find("form.fs-musikstueck button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.fs-musikstueck").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Post));
        var post = handler.Anfragen.Last(a => a.V == HttpMethod.Post);
        Assert.Multiple(() =>
        {
            Assert.That(post.A, Is.EqualTo("/api/musikstuecke"));
            Assert.That(post.R, Does.Contain("\"titel\":\"Fliegermarsch\""));
            Assert.That(post.R, Does.Contain("\"komponist\":\"Hermann Dostal\""));
            Assert.That(post.R, Does.Contain("\"taktart\":\"2/4\""));
            Assert.That(post.R, Does.Contain("\"schwierigkeitsgrad\":3"));
            Assert.That(post.R, Does.Contain("\"genreId\":42"));
            Assert.That(post.R, Does.Contain("\"vortragsartId\":53"));
            // FeldEingabe.Leer: ein nicht ausgefuelltes Feld geht als null hinaus, nicht als
            // leere Zeichenkette - der Server wuerde "" sonst als erfassten Wert ablegen.
            Assert.That(post.R, Does.Contain("\"verlag\":null"));
        });
    }

    /// Die Nebenfunktion der Vorlage, die der Brief ausdruecklich uebernimmt: Nach dem
    /// Anlegen geht es auf die Bearbeiten-Seite des NEUEN Datensatzes, damit sich gleich
    /// Dateien anhaengen lassen.
    [Test]
    public void Nach_dem_Anlegen_geht_es_auf_die_Bearbeiten_Seite_des_neuen_Datensatzes()
    {
        handler.NeueId = 31;
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-musikstueck").Count == 1);

        cut.Find("input[name=titel]").Change("Fliegermarsch");
        Waehle(cut, "vortragsart", "Marsch");

        cut.WaitForState(() => !cut.Find("form.fs-musikstueck button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.fs-musikstueck").Submit();

        var navigation = Services.GetRequiredService<NavigationManager>();
        cut.WaitForState(() => navigation.Uri.Contains("musikstuecke/"));
        Assert.That(navigation.Uri, Does.EndWith("/musikstuecke/31/bearbeiten"));
    }

    /// Ohne Vortragsart gibt es kein Anlegen - sie ist im DTO Pflicht. Die Meldung spart den
    /// 400 und sagt, was fehlt.
    [Test]
    public void Ohne_Vortragsart_wird_nichts_angelegt()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-musikstueck").Count == 1);

        cut.Find("input[name=titel]").Change("Fliegermarsch");
        cut.WaitForState(() => !cut.Find("form.fs-musikstueck button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.fs-musikstueck").Submit();

        cut.WaitForState(() => cut.Markup.Contains("Bitte eine Vortragsart auswählen."));
        Assert.That(handler.Anfragen.Any(a => a.V == HttpMethod.Post), Is.False);
    }

    /// Befund B3: `MusikstueckFormular` warf den Rueckgabewert von `Ladehelfer.Fehlermeldung`
    /// weg. Faellt `stammdaten/notengattungen` oder `stammdaten/vortragsarten` aus, stehen
    /// Genre und Vortragsart als leere Klapplisten da - ohne jede Meldung. Der Benutzer
    /// fuellt das Formular aus, klickt "Anlegen" und bekommt "Bitte eine Vortragsart
    /// auswählen.", obwohl es nichts auszuwaehlen gibt. Die Vorlage (LookupSelect.tsx) zeigt
    /// an dieser Stelle "Werte für … konnten nicht geladen werden".
    [Test]
    public void Ein_Ladefehler_der_Auswahlfelder_wird_gemeldet()
    {
        handler.StammdatenFehler = HttpStatusCode.InternalServerError;

        var cut = Seite();

        cut.WaitForState(() => cut.Markup.Contains("Stammdaten nicht erreichbar"));
        Assert.That(cut.FindAll("form.fs-musikstueck"), Has.Count.EqualTo(1),
            "Das Formular selbst bleibt bedienbar - nur die beiden Auswahlfelder sind leer.");
    }

    /// Die Gegenprobe: Laedt alles, steht keine Meldung da. Sonst waere ein fest
    /// eingebauter Hinweis gruen.
    [Test]
    public void Ohne_Ladefehler_steht_keine_Meldung()
    {
        var cut = Seite();

        cut.WaitForState(() => cut.FindAll("form.fs-musikstueck").Count == 1);
        Assert.That(cut.Markup, Does.Not.Contain("konnten nicht geladen werden"));
    }
}
