using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Kunden;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Seiten.Verwaltung;
using Fortissimo.Web.Tests.Bausteine;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class KundenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<KundeDto> Kunden { get; set; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(Kunden, options: JsonVertrag.Optionen),
            });
    }

    private static KundeDto Kunde(int id = 12, string name = "Schützenverein Nord",
        KundeStatus status = KundeStatus.KUNDE, string? ort = "Bremen") =>
        new(id, 900L, name, status, "Frau Dahlke", "Deichweg 3", "28199", ort, "0421 123456",
            "kontakt@sv-nord.example", "Festplatz", "14:00", "Vereinsheim", "13:15",
            "Einmarsch, drei Stücke, Ausmarsch", 180, 45,
            new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc));

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler { Kunden = [Kunde()] };
        Services.AddSingleton(ApiMit(handler));
    }

    /// Der Status ist ein Enum - in der Spalte muss der deutsche Name stehen, nicht
    /// "ERSTANFRAGE". Gegenstueck zu STATUS_LABELS in der Vorlage.
    [TestCase(KundeStatus.ERSTANFRAGE, "Erstanfrage")]
    [TestCase(KundeStatus.KUNDE, "Kunde")]
    public void Zeigt_den_Status_deutsch(KundeStatus status, string erwartet)
    {
        handler.Kunden = [Kunde(status: status)];

        var cut = MitDialogen<Kunden>();

        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.That(cut.FindAll("tbody tr td")[3].TextContent.Trim(), Is.EqualTo(erwartet));
    }

    [Test]
    public void Ein_leeres_Feld_steht_als_Gedankenstrich()
    {
        handler.Kunden = [Kunde(ort: null)];

        var cut = MitDialogen<Kunden>();

        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.That(cut.FindAll("tbody tr td")[2].TextContent.Trim(), Is.EqualTo("–"));
    }

    /// Die Standard-Vorbelegungen sind vorgabeweise verborgen - sie gehoeren ins Formular,
    /// nicht in die Uebersicht. Ueber die Spaltenauswahl muessen sie erreichbar sein.
    [Test]
    public void Der_Standard_Auftrittsort_laesst_sich_einblenden()
    {
        var cut = MitDialogen<Kunden>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.That(cut.Find("tbody tr").TextContent, Does.Not.Contain("Festplatz"));

        SpalteEinblenden<KundeDto>(cut, "Standard-Auftrittsort");

        cut.WaitForState(() => cut.Find("tbody tr").TextContent.Contains("Festplatz"));
    }

    [Test]
    public void Merkt_sich_die_Reihenfolge_fuer_das_Blaettern()
    {
        handler.Kunden = [Kunde(id: 12), Kunde(id: 5, name: "Kirchengemeinde Süd")];
        var speicher = new ReihenfolgespeicherFake();
        Services.AddSingleton<IReihenfolgespeicher>(speicher);

        var cut = MitDialogen<Kunden>();

        cut.WaitForState(() => speicher.Stand.ContainsKey("kunden"));
        Assert.That(speicher.Stand["kunden"], Is.EqualTo(new[] { 12, 5 }));
    }

    /// Befund B6: Die Spaltenliste ist eine ausdrueckliche Zusage des Briefs ("bei neuen
    /// Listen alle DTO-Felder als Zusatzspalten anbieten", 16 statt der 9 der Vorlage), und
    /// davon war genau eine Spalte festgenagelt. Neun der sechzehn zu streichen liess 319
    /// von 319 Tests gruen.
    ///
    /// Id und AltId haben bewusst keine Spalte - die eine ist die Kennung der Zeile, die
    /// andere eine Altsystem-Nummer; 18 DTO-Felder ergeben so genau 16 Spalten.
    [Test]
    public void Alle_sechzehn_Spalten_stehen_in_der_Auswahl()
    {
        var cut = MitDialogen<Kunden>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.Find("button[aria-label='Spalten auswählen']").Click();
        cut.WaitForState(() => cut.FindAll("div.mud-menu-item").Count > 0);

        var eintraege = cut.FindAll("div.mud-menu-item");
        Assert.Multiple(() =>
        {
            Assert.That(eintraege.Select(e => e.TextContent.Trim()), Is.EqualTo(new[]
            {
                "Name", "Ansprechpartner", "Ort", "Status", "Telefon", "E-Mail", "Straße", "PLZ",
                "Standard-Auftrittsort", "Standard-Auftrittszeit", "Standard-Treffpunkt",
                "Standard-Treffpunktzeit", "Standard-Ablaufplan", "Standard-Dauer gesamt",
                "Standard-Dauer Auftritt", "Angelegt",
            }));
            // Sichtbar sind dieselben vier wie in der Vorlage, in derselben Reihenfolge -
            // alles Weitere ist ueber die Auswahl erreichbar, aber vorgabeweise verborgen.
            Assert.That(eintraege.Where(e => e.QuerySelector("input[type=checkbox]")!.HasAttribute("checked"))
                    .Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[] { "Name", "Ansprechpartner", "Ort", "Status" }));
            Assert.That(cut.FindAll("thead th").Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[] { "Name", "Ansprechpartner", "Ort", "Status" }));
        });
    }

    /// Befund B6: `LeerText` nennt der Brief unter den Nebenfunktionen der Vorlage
    /// ausdruecklich, geprueft war er nicht - auf "SABOTAGE" umgestellt blieb alles gruen.
    [Test]
    public void Ohne_Kunden_steht_ein_Satz_statt_einer_leeren_Tabelle()
    {
        handler.Kunden = [];

        var cut = MitDialogen<Kunden>();

        cut.WaitForState(() => cut.FindAll("div[role=status]").Count == 0);
        Assert.That(cut.Markup, Does.Contain("Noch keine Kunden angelegt."));
        // Die Tabelle rendert seit Befund B-06 auch bei leerer Liste - sonst waere der
        // Anlegen-Knopf in ihrer Werkzeugleiste weg und der erste Kunde nicht anzulegen.
        // Der Satz steht deshalb IN der Tabelle (NoRecordsContent), nicht an ihrer Stelle.
        var zeilen = cut.FindAll("tbody tr");
        Assert.That(zeilen, Has.Count.EqualTo(1));
        Assert.That(zeilen[0].TextContent, Does.Contain("Noch keine Kunden angelegt."));
    }

    /// Befund B6: Der Druckknopf verschwand ersatzlos, wenn `DruckTitel` gestrichen wurde -
    /// ohne dass ein Test rot wurde. Die Vorlage druckt die Liste (druckTitel="Kunden").
    [Test]
    public void Die_Liste_laesst_sich_drucken()
    {
        var cut = MitDialogen<Kunden>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        Assert.That(cut.FindAll("button").Any(b => b.TextContent.Contains("Drucken")), Is.True,
            "Ohne DruckTitel faellt der Druckknopf ersatzlos weg.");
    }

    /// Befund B6: Zeilenklick-Ziel und "Neuer Kunde" liessen sich beide auf /sabotage
    /// umbiegen, ohne dass ein Test rot wurde.
    [Test]
    public void Ein_Zeilenklick_fuehrt_zum_Kunden_und_der_Knopf_zum_Anlegen()
    {
        var cut = MitDialogen<Kunden>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.That(cut.FindAll("a").Single(a => a.TextContent.Contains("Neuer Kunde")).GetAttribute("href"),
            Is.EqualTo("/kunden/neu"));

        cut.Find("tbody tr").Click();

        var navigation = Services.GetRequiredService<NavigationManager>();
        cut.WaitForState(() => navigation.Uri.Contains("kunden/"));
        Assert.That(navigation.Uri, Does.EndWith("/kunden/12/bearbeiten"));
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = MitDialogen<Kunden>();

        cut.WaitForState(() => cut.Markup.Contains("Die Daten konnten nicht geladen werden."));
        Assert.Pass();
    }
}
