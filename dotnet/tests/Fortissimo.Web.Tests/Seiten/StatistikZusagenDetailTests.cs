using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Statistik;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// <summary>Represents the tests of <see cref="StatistikZusagenDetail"/>.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class StatistikZusagenDetailTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<ZusageDetailZeileDto> Zeilen { get; set; } =
        [
            new(41, new DateTime(2026, 10, 12), "Herbstfest", ZusageStatus.ZUGESAGT, false),
            new(40, new DateTime(2026, 5, 1), "Maiumzug", ZusageStatus.ABGESAGT, false),
        ];
        public int? Naechstes { get; set; } = 23;
        public List<string> Anfragen { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.PathAndQuery;
            Anfragen.Add(pfad);
            if (!pfad.Contains("statistik/zuverlaessigkeit/", StringComparison.Ordinal))
                throw new InvalidOperationException($"unerwarteter Pfad: {pfad}");
            var daten = new ZusagenDetailDto(14, "Bernd Ohlert", 9, 13, null, Naechstes, Zeilen);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(daten, options: JsonVertrag.Optionen),
            });
        }
    }

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(string art = "Zusagen")
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo($"/statistik/zuverlaessigkeit/14?art={art}");
        return Render(builder =>
        {
            builder.OpenComponent<MudBlazor.MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<StatistikZusagenDetail>(1);
            builder.AddAttribute(2, nameof(StatistikZusagenDetail.MitgliedId), 14);
            builder.CloseComponent();
        });
    }

    [Test]
    public void Zeigt_Name_Verhaeltnis_und_Zeilen()
    {
        var cut = Seite("Fehlt");

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Bernd Ohlert"));
            Assert.That(cut.Markup, Does.Contain("9 von 13"));
            Assert.That(cut.Markup, Does.Contain("Herbstfest"));
            Assert.That(cut.Markup, Does.Contain("12.10.2026"));
            Assert.That(handler.Anfragen.Single(), Does.EndWith("zuverlaessigkeit/14?art=Fehlt"));
        });
    }

    [Test]
    public void Blaettern_fuehrt_zum_Nachbarmitglied_und_fehlt_ohne_Nachbarn()
    {
        var ziele = Seite().FindAll("a").Select(a => a.GetAttribute("href")).ToList();

        Assert.That(ziele, Does.Contain("/statistik/zuverlaessigkeit/23?art=Zusagen"));
        Assert.That(ziele.Count(z => z!.StartsWith("/statistik/zuverlaessigkeit/")), Is.EqualTo(1));
    }

    [Test]
    public void Ohne_Saetze_steht_ein_Satz()
    {
        handler.Zeilen = [];

        Assert.That(Seite().Markup, Does.Contain("Keine durchgeführten Termine mit Anfrage."));
    }

    [Test]
    public void Zeile_oeffnet_den_Termin_mit_Rueckweg()
    {
        var cut = Seite("Fehlt");

        cut.FindAll("tbody tr td").First(td => td.TextContent.Contains("Herbstfest")).Click();

        Assert.That(Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith(
            "/termine/41/bearbeiten?zurueck=%2Fstatistik%2Fzuverlaessigkeit%2F14%3Fart%3DFehlt"));
    }
}
