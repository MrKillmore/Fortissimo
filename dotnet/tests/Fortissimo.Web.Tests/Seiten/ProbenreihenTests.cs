using Microsoft.AspNetCore.Components;
using MudBlazor;
using Fortissimo.Web.Bausteine;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Probenreihen;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ProbenreihenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<ProbenreiheDto> Reihen { get; set; } = [];
        public List<(HttpMethod Verfahren, string Adresse, string Rumpf)> Anfragen { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));

            if (anfrage.Method != HttpMethod.Get)
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(Reihen.FirstOrDefault() ?? Reihe(), options: JsonVertrag.Optionen),
                };

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(Reihen, options: JsonVertrag.Optionen),
            };
        }
    }

    private static ProbenreiheDto Reihe(int id = 1, string wert = "Hauptorchester", int? wochentag = 2,
        string? startzeit = "19:00", string? endzeit = "21:00", string? probenort = "Vereinsheim",
        int sortierung = 10, bool aktiv = true) =>
        new(id, wert, wochentag, startzeit, endzeit, probenort, sortierung, aktiv);

    private ApiHandler handler = null!;


    /// **Seit dem 2026-09-15 ist das Formular eine Seite, kein Dialog.** Die Tests rendern
    /// die Formularkomponente deshalb unmittelbar statt sie ueber die Liste zu oeffnen.
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Formular(ProbenreiheDto? reihe)
    {
        return Render(b =>
        {
            b.OpenComponent<MudPopoverProvider>(0);
            b.CloseComponent();
            b.OpenComponent<MudDialogProvider>(1);
            b.CloseComponent();
            b.OpenComponent<ProbenreiheFormular>(2);
            b.AddAttribute(3, "Reihe", reihe);
            b.CloseComponent();
        });
    }

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    /// Der Rhythmus ist aus drei nullbaren Feldern zusammengesetzt - fehlt eines, steht ein
    /// Strich statt "Dienstag –".
    [TestCase(2, "19:00", "21:00", "Dienstag 19:00–21:00")]
    [TestCase(null, "19:00", "21:00", "–")]
    [TestCase(2, null, "21:00", "–")]
    public void Zeigt_den_Rhythmus_aus_Wochentag_und_Uhrzeit(int? wochentag, string? start, string? ende, string erwartet)
    {
        handler.Reihen = [Reihe(wochentag: wochentag, startzeit: start, endzeit: ende)];

        var cut = MitDialogen<Probenreihen>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.That(cut.FindAll("tbody tr td")[1].TextContent.Trim(), Is.EqualTo(erwartet));
    }

    /// **Seit dem 2026-09-15 fuehrt der Zeilenklick auf eine Seite** statt einen Dialog zu
    /// oeffnen - die Liste selbst zeigt weiterhin kein Formular.
    [Test]
    public void Ein_Zeilenklick_fuehrt_auf_die_Formularseite()
    {
        handler.Reihen = [Reihe()];

        var cut = MitDialogen<Probenreihen>();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.That(cut.FindAll("form.fs-probenreihe"), Is.Empty, "Die Liste zeigt kein Formular.");

        cut.Find("tbody tr").Click();

        var navigation = (Bunit.TestDoubles.BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.EndWith("/probenreihen/1/bearbeiten"));
    }

    /// Ein geleertes Textfeld muss als ausdrueckliches null hinausgehen, sonst bleibt der alte
    /// Probenort stehen und der Benutzer sieht ein erfolgreiches Speichern ohne Wirkung.
    /// Genau der Fall, fuer den es Feld<T> gibt.
    [Test]
    public void Ein_geleertes_Feld_geht_als_ausdrueckliches_null_hinaus()
    {
        handler.Reihen = [Reihe()];

        var cut = Formular(handler.Reihen.First());

        cut.Find("input[name=probenort]").Change("");
        cut.Find("form.fs-probenreihe").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Patch), Is.True));
        var patch = handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Patch);
        Assert.That(patch.Adresse, Is.EqualTo("/api/probenreihen/1"));
        Assert.That(patch.Rumpf, Does.Contain("\"probenort\":null"));
        Assert.That(patch.Rumpf, Does.Not.Contain("\"wert\""), "Der unveraenderte Name darf nicht mitgehen.");
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = MitDialogen<Probenreihen>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden.")));
    }

    /// Befund B2 der Nachpruefung von 4c, hier als Bestandsproblem seit 4b: Der Stern am
    /// Pflichtfeld versprach eine Pruefung, die es nicht gab. Jetzt sperrt das leere Feld
    /// den Knopf - die Regel selbst steht in `FormularDialog`/`Pflichtfeld`.
    [Test]
    public void Ohne_Namen_bleibt_das_Speichern_gesperrt()
    {
        var cut = Formular(null);

        Assert.That(cut.Find("form.fs-probenreihe button[type=submit]").HasAttribute("disabled"), Is.True,
            "Das leere Pflichtfeld sperrt das Speichern.");

        cut.Find("input[name=wert]").Change("Jungspielleute");

        cut.WaitForState(() => !cut.Find("form.fs-probenreihe button[type=submit]").HasAttribute("disabled"));
        Assert.Pass();
    }

    /// Der Nachzug aus Teilplan 4b: Das Ziel /probenreihen/{id} entstand erst mit 4e.
    [Test]
    public void Jede_Zeile_fuehrt_zu_ihren_Einzelproben()
    {
        handler.Reihen = [Reihe(id: 71)];

        var cut = MitDialogen<Probenreihen>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count > 0);

        // Pfadzusicherung (Regel 9): die Id der Zeile, nicht 1.
        Assert.That(cut.Find("tbody tr a.fs-einzelproben").GetAttribute("href"),
            Is.EqualTo("/probenreihen/71"));
    }

    // **Zwei Tests sind hier am 2026-09-15 entfallen**: Sie prueften den Verweis
    // "Einzelproben" IM Formulardialog und seine Abwesenheit beim Anlegen. Seit das
    // Formular eine Seite ist, steht der Verweis im Seitenkopf von
    // `/probenreihen/{id}/bearbeiten` - eine Seite, die es beim Anlegen gar nicht gibt.
    // Der Weg aus der LISTE zu den Einzelproben ist unveraendert abgedeckt (siehe
    // `Jede_Zeile_fuehrt_zu_ihren_Einzelproben`).

}
