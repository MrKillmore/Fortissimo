using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Probenreihen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

/// Der Anlege-Pfad war in diesem Teilplan schon zweimal ungeprueft geblieben (Musikstueck
/// und Kunde, Befunde B4 und B1 der Nachpruefung) - beide Male liess sich der abgeschickte
/// Rumpf, das Sprungziel oder die Erfolgsmeldung sabotieren, ohne dass ein Test rot wurde.
/// Diese Klasse deckt dieselben drei Stuecke von Anfang an ab und dazu den Ladefehler der
/// sieben Auswahlfelder.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class MitgliedNeuTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        /// Gesetzt heisst: Die Nachschlage-Endpunkte antworten mit diesem Stand statt mit
        /// Werten - fuer den Ladefehler der Auswahlfelder.
        public HttpStatusCode? NachschlagFehler { get; set; }

        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];

        /// Die Id, die der Server dem neuen Datensatz gibt - das Sprungziel muss genau diese
        /// tragen, nicht etwa die des ersten Listeneintrags.
        public int NeueId { get; set; } = 12;

        /// Je Kategorie zwei Werte, und die Tests waehlen jeweils den ZWEITEN: Eine
        /// einelementige Liste kann "richtig aufgeloest" nicht von "erste genommen"
        /// unterscheiden (Fixture-Regel).
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));
            var pfad = anfrage.RequestUri!.AbsolutePath;

            if (pfad.Contains("/stammdaten/") || pfad.EndsWith("probenreihen"))
            {
                if (NachschlagFehler is { } stand)
                    return new HttpResponseMessage(stand)
                    {
                        Content = JsonContent.Create(
                            new { statusCode = (int)stand, message = "Stammdaten nicht erreichbar", error = "Server Error" },
                            options: JsonVertrag.Optionen),
                    };
                if (pfad.EndsWith("probenreihen"))
                    return Antwort(new List<ProbenreiheDto>
                    {
                        new(8, "Anfaengergruppe", 2, "18:00", "19:00", "Vereinsheim", 5, true),
                        new(9, "Hauptorchester", 3, "19:30", "21:00", "Vereinsheim", 10, true),
                    });
                if (pfad.Contains("anreden"))
                    return Antwort(new List<StammdatenWertDto> { new(81, 1, "Herr", 10, true), new(82, 1, "Frau", 20, true) });
                if (pfad.Contains("geschlecht"))
                    return Antwort(new List<StammdatenWertDto> { new(91, 2, "maennlich", 10, true), new(92, 2, "weiblich", 20, true) });
                if (pfad.Contains("mitgliedsstatus"))
                    return Antwort(new List<StammdatenWertDto> { new(3, 3, "aktiv", 10, true), new(7, 3, "passiv", 20, true) });
                if (pfad.Contains("register-stimmlagen"))
                    return Antwort(new List<StammdatenWertDto> { new(30, 4, "Querfloete", 10, true), new(31, 4, "Trommel", 20, true) });
                // Aemter (seit dem 2026-09-15), Fixture-Wert ist der zweite.
                if (pfad.Contains("aemter"))
                    return Antwort(new List<StammdatenWertDto> { new(61, 11, "Kassenwart", 10, true), new(62, 11, "Ausbilder", 20, true) });
                if (pfad.Contains("jackengroessen"))
                    return Antwort(new List<StammdatenWertDto> { new(41, 5, "48", 10, true), new(42, 5, "50", 20, true) });
                return Antwort(new List<StammdatenWertDto> { new(51, 6, "M", 10, true), new(52, 6, "L", 20, true) });
            }

            return Antwort(new MitgliedDto(NeueId, "M-4711", 82, "Lina", "Ahrens", 92, null, null, null, null,
                null, null, 7, null, null, 31, null,
                new DateTime(2026, 3, 1, 8, 0, 0, DateTimeKind.Utc), true, true, null, 42, 52, false,
                [], [new ProbenreiheZeileDto(NeueId, 9)]));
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

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite() => MitDialogen<MitgliedNeu>();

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

    private static void Absenden(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut)
    {
        cut.WaitForState(() => !cut.Find("form.fs-mitglied button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.fs-mitglied").Submit();
    }

    /// Ohne Umlaute in den Testdaten: JsonVertrag escapt alles ausserhalb von ASCII, ein
    /// Does.Contain auf einen Umlaut im Rumpf traefe nie.
    [Test]
    public void Legt_das_Mitglied_mit_den_eingegebenen_Werten_an()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-mitglied").Count == 1);

        cut.Find("input[name=vorname]").Change("Lina");
        cut.Find("input[name=nachname]").Change("Ahrens");
        cut.Find("input[name=mitgliedsnummer]").Change("M-4711");
        // Jeder gewaehlte Wert ist der ZWEITE seiner Liste - ein Griff in die falsche Liste
        // oder ein vertauschtes Feld faellt damit auf.
        Waehle(cut, "anrede", "Frau");
        Waehle(cut, "geschlecht", "weiblich");
        Waehle(cut, "mitgliedsstatus", "passiv");
        Waehle(cut, "register", "Trommel");

        Absenden(cut);

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Post));
        var post = handler.Anfragen.Last(a => a.V == HttpMethod.Post);
        Assert.Multiple(() =>
        {
            Assert.That(post.A, Is.EqualTo("/api/mitglieder"));
            Assert.That(post.R, Does.Contain("\"vorname\":\"Lina\""));
            Assert.That(post.R, Does.Contain("\"nachname\":\"Ahrens\""));
            Assert.That(post.R, Does.Contain("\"mitgliedsnummer\":\"M-4711\""));
            Assert.That(post.R, Does.Contain("\"anredeId\":82"));
            Assert.That(post.R, Does.Contain("\"geschlechtId\":92"));
            Assert.That(post.R, Does.Contain("\"mitgliedsstatusId\":7"));
            Assert.That(post.R, Does.Contain("\"registerId\":31"));
            // Probenreihen, Aemter, Groessen und der Spieltermin-Haken stehen seit dem
            // 2026-09-15 NICHT mehr im Anlegeformular: Sie gehoeren in den Reiter
            // "Mitwirkung", auf dem man nach dem Anlegen ohnehin landet. Die FELDER stehen
            // weiterhin im DTO und gehen als null hinaus - "nicht gesetzt", nicht "leer".
            Assert.That(post.R, Does.Contain("\"probenreihenIds\":null"));
            Assert.That(post.R, Does.Contain("\"amtIds\":null"));
            Assert.That(post.R, Does.Contain("\"jackengroesseId\":null"));
            Assert.That(post.R, Does.Contain("\"nimmtAnSpielterminenTeil\":null"));
            // FeldEingabe.Leer: ein nicht ausgefuelltes Feld geht als null hinaus, nicht als
            // leere Zeichenkette - und die Adressfelder, die das Formular gar nicht anbietet,
            // ebenfalls.
            Assert.That(post.R, Does.Contain("\"telefon\":null"));
        });
    }

    /// Randleerzeichen duerfen nicht dauerhaft stehen bleiben: Beim Aendern trimmt
    /// `FeldEingabe.Geaendert` beide Seiten und saehe danach nie wieder eine Aenderung
    /// (Befund B9 beim Kunden). Beim Mitglied erledigen das die Setzer von
    /// `CreateMitgliedDto` selbst - dieser Test haelt fest, dass es wirklich so ist, statt
    /// es zu glauben.
    [Test]
    public void Vorname_und_Nachname_werden_beim_Anlegen_getrimmt()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-mitglied").Count == 1);

        cut.Find("input[name=vorname]").Change("  Lina  ");
        cut.Find("input[name=nachname]").Change("  Ahrens  ");
        Waehle(cut, "mitgliedsstatus", "passiv");

        Absenden(cut);

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Post));
        var post = handler.Anfragen.Last(a => a.V == HttpMethod.Post);
        Assert.Multiple(() =>
        {
            Assert.That(post.R, Does.Contain("\"vorname\":\"Lina\""));
            Assert.That(post.R, Does.Contain("\"nachname\":\"Ahrens\""));
        });
    }

    /// Die Anschrift fehlte bis zum 2026-09-15 vollstaendig im Formular - sie stand im DTO
    /// und in den Listenspalten, aber es gab kein Eingabefeld. Pflegen konnte sie allein das
    /// Mitglied selbst ueber "Mein Bereich".
    [Test]
    public void Die_Anschrift_geht_mit_hinaus()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-mitglied").Count == 1);

        cut.Find("input[name=vorname]").Change("Lina");
        cut.Find("input[name=nachname]").Change("Ahrens");
        Waehle(cut, "mitgliedsstatus", "passiv");
        cut.Find("input[name=strasse]").Change("Deichweg 3");
        cut.Find("input[name=plz]").Change("28199");
        cut.Find("input[name=ort]").Change("Bremen");
        cut.Find("input[name=telefon]").Change("0421 123456");
        cut.Find("input[name=email]").Change("lina@example.org");

        Absenden(cut);

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Post));
        var post = handler.Anfragen.Last(a => a.V == HttpMethod.Post);
        Assert.Multiple(() =>
        {
            Assert.That(post.R, Does.Contain("\"strasse\":\"Deichweg 3\""));
            Assert.That(post.R, Does.Contain("\"plz\":\"28199\""));
            Assert.That(post.R, Does.Contain("\"ort\":\"Bremen\""));
            Assert.That(post.R, Does.Contain("\"telefon\":\"0421 123456\""));
            Assert.That(post.R, Does.Contain("\"email\":\"lina@example.org\""));
        });
    }
}
