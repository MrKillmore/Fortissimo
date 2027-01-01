using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Erziehungsberechtigungen;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ErziehungsberechtigteTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<ErziehungsberechtigungDto> Verknuepfungen { get; set; } = [];
        public List<MitgliedDto> Mitglieder { get; set; } = [];
        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];

        /// Gesetzt heisst: Das Verknuepfen scheitert an einem Verbindungsabbruch - eine
        /// `HttpRequestException`, KEIN `ApiFehler`. Das Laden bleibt unberuehrt, sonst
        /// stuende das Formular gar nicht erst da.
        public bool AnlegenBrichtAb { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));
            if (AnlegenBrichtAb && anfrage.Method == HttpMethod.Post)
                throw new HttpRequestException("Verbindung fehlgeschlagen");
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (pfad.EndsWith("mitglieder")) return Antwort(Mitglieder);
            if (anfrage.Method == HttpMethod.Get) return Antwort(Verknuepfungen);
            return Antwort(Verknuepfungen.FirstOrDefault()
                ?? new ErziehungsberechtigungDto(1, 4, 21, new(21, "Ute", "Bruns", "M21")));
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    private static MitgliedDto Mitglied(int id, string vorname, string nachname, string? nummer) =>
        new(id, nummer, null, vorname, nachname, null, null, null, null, null, null, null, 3, null, null,
            null, null, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), true, true,
            null, null, null, false, [], []);

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler
        {
            Mitglieder =
            [
                Mitglied(4, "Kind", "Bruns", "M4"),
                Mitglied(21, "Ute", "Bruns", "M21"),
                Mitglied(22, "Olaf", "Cordes", null),
            ],
        };
        Services.AddSingleton(ApiMit(handler));
    }

    /// Nur der MudDialogProvider, KEIN MudPopoverProvider - Begruendung siehe
    /// InstrumentenzuordnungenTests.Liste(): Zwei Popover-Provider im selben BunitContext
    /// melden sich bei derselben Abschnittskennung an und werfen.
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Liste() =>
        Render(b =>
        {
            b.OpenComponent<MudDialogProvider>(0);
            b.CloseComponent();
            b.OpenComponent<Erziehungsberechtigte>(1);
            b.AddAttribute(2, nameof(Erziehungsberechtigte.KindId), 4);
            b.CloseComponent();
        });

    /// Das Kind selbst und bereits Verknuepfte duerfen nicht angeboten werden - sonst
    /// waere ein Mitglied sein eigener Erziehungsberechtigter.
    [Test]
    public void Weder_das_Kind_selbst_noch_bereits_Verknuepfte_stehen_zur_Auswahl()
    {
        handler.Verknuepfungen = [new(1, 4, 21, new(21, "Ute", "Bruns", "M21"))];
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("input[name=erziehungsberechtigter]").Count == 1);

        cut.Find("input[name=erziehungsberechtigter]").Input("  ");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(klappliste.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim()),
            Is.EqualTo(new[] { "Cordes, Olaf" }));
    }

    /// Die Mitgliedsnummer steht in Klammern dahinter - bei zwei "Bruns, Ute" ist sie das
    /// Einzige, was sie unterscheidet. Fehlt sie, bleibt die Klammer weg.
    [Test]
    public void Die_Auswahl_zeigt_die_Mitgliedsnummer_wenn_es_eine_gibt()
    {
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("input[name=erziehungsberechtigter]").Count == 1);

        cut.Find("input[name=erziehungsberechtigter]").Input("  ");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(klappliste.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim()),
            Is.EqualTo(new[] { "Bruns, Ute (M21)", "Cordes, Olaf" }));
    }

    [Test]
    public void Eine_neue_Verknuepfung_geht_mit_der_Id_hinaus()
    {
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("input[name=erziehungsberechtigter]").Count == 1);

        cut.Find("input[name=erziehungsberechtigter]").Input("Cordes");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();
        cut.Find("form.fs-eltern-neu").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Post));
        var post = handler.Anfragen.Last(a => a.V == HttpMethod.Post);
        Assert.That(post.A, Is.EqualTo("/api/mitglieder/4/erziehungsberechtigte"));
        Assert.That(post.R, Does.Contain("\"erziehungsberechtigterId\":22"));

        // Auch das Anlegen meldet - wortgleich zur Vorlage
        // (ErziehungsberechtigteList.tsx:55), Befund S1-5.
        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        Assert.That(snackbar.ShownSnackbars.Select(s => s.Message?.ToString()),
            Has.Some.EqualTo("Erziehungsberechtigter verknüpft."));
    }

    /// Derselbe Fall wie bei den Instrumentenzuordnungen (Befund B4 der Nachpruefung):
    /// Ein Verbindungsabbruch beim Verknuepfen blieb stumm, weil `Hinzufuegen` nur
    /// `ApiFehler` fing. Die Meldung ist wortgleich zu RueckfrageDialog.
    [Test]
    public void Ein_Verbindungsabbruch_beim_Verknuepfen_wird_gemeldet()
    {
        handler.AnlegenBrichtAb = true;
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("input[name=erziehungsberechtigter]").Count == 1);

        cut.Find("input[name=erziehungsberechtigter]").Input("Cordes");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();
        cut.Find("form.fs-eltern-neu").Submit();

        cut.WaitForState(() => cut.FindAll("div.mud-alert").Count > 0);
        Assert.That(cut.Find("div.mud-alert").TextContent,
            Does.Contain("Das hat nicht geklappt. Bitte später noch einmal versuchen."));
    }

    /// Als einzige der fuenf Unterseiten hatte diese keinen Ladefehler-Test (Befund B10).
    /// Ein still verschluckter Ladefehler zeigte "Noch keine Erziehungsberechtigten
    /// hinterlegt." - eine Aussage ueber die Daten statt ueber den Ausfall, und bei einem
    /// minderjaehrigen Mitglied die falsche Auskunft.
    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = Liste();

        cut.WaitForState(() => cut.Markup.Contains("Die Daten konnten nicht geladen werden."));
        Assert.Pass();
    }

    [Test]
    public void Das_Entfernen_fragt_nach_und_schickt_dann_DELETE()
    {
        handler.Verknuepfungen = [new(1, 4, 21, new(21, "Ute", "Bruns", "M21"))];
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("li.fs-eltern").Count == 1);

        cut.FindAll("button").First(b => b.TextContent.Contains("Entfernen")).Click();

        cut.WaitForState(() => cut.FindAll("form.fs-rueckfrage").Count == 1);
        cut.Find("form.fs-rueckfrage").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Delete));
        Assert.That(handler.Anfragen.Last(a => a.V == HttpMethod.Delete).A,
            Is.EqualTo("/api/erziehungsberechtigungen/1"));
    }
}
