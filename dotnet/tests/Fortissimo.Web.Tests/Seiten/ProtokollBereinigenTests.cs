using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Protokoll;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Der einzige Schreibpfad der Protokollseite. Gegen den echten MudDialogProvider im
/// selben Renderbaum (Muster aus ProfilTests) statt gegen eine Attrappe des
/// DialogService - sonst pruefte der Test die Rueckfrage nicht, sondern ersetzte sie.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ProtokollBereinigenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public int Geloescht { get; set; }
        public int BereinigungsAufrufe { get; private set; }
        public int LadeAufrufe { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            if (anfrage.Method == HttpMethod.Post)
            {
                BereinigungsAufrufe++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new BereinigungsErgebnis(Geloescht), options: JsonVertrag.Optionen),
                });
            }

            LadeAufrufe++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new List<ProtokollEintragDto>(), options: JsonVertrag.Optionen),
            });
        }
    }

    private ApiHandler handler = null!;

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite()
    {
        Services.AddSingleton(ApiMit(handler));
        return MitDialogen<Protokoll>();
    }

    [SetUp]
    public void Setup() => handler = new ApiHandler();

    /// Ohne Rueckfrage kein Loeschen: Der Klick allein darf nichts an den Server schicken.
    [Test]
    public void Der_Knopf_fragt_erst_zurueck()
    {
        var seite = Seite();

        seite.FindAll("button").Single(b => b.TextContent.Trim() == "Jetzt bereinigen").Click();

        seite.WaitForAssertion(() => Assert.That(seite.Markup, Does.Contain("Das lässt sich nicht rückgängig machen.")));
        Assert.That(handler.BereinigungsAufrufe, Is.Zero);
    }

    [Test]
    public void Abbrechen_laesst_das_Protokoll_unangetastet()
    {
        var seite = Seite();
        seite.FindAll("button").Single(b => b.TextContent.Trim() == "Jetzt bereinigen").Click();
        seite.WaitForAssertion(() => Assert.That(seite.FindAll("button").Any(b => b.TextContent.Trim() == "Abbrechen"), Is.True));

        seite.FindAll("button").Single(b => b.TextContent.Trim() == "Abbrechen").Click();

        seite.WaitForAssertion(() => Assert.That(seite.Markup, Does.Not.Contain("Das lässt sich nicht rückgängig machen.")));
        Assert.That(handler.BereinigungsAufrufe, Is.Zero);
    }

    /// Nach dem Bereinigen muss die Liste neu geladen werden - sonst zeigt die Seite
    /// Eintraege, die es nicht mehr gibt.
    [Test]
    public void Bestaetigen_bereinigt_und_laedt_die_Liste_neu()
    {
        handler.Geloescht = 3;
        var seite = Seite();
        seite.WaitForAssertion(() => Assert.That(handler.LadeAufrufe, Is.EqualTo(1)));
        seite.FindAll("button").Single(b => b.TextContent.Trim() == "Jetzt bereinigen").Click();
        seite.WaitForAssertion(() => Assert.That(seite.FindAll("button").Any(b => b.TextContent.Trim() == "Bereinigen"), Is.True));

        seite.FindAll("button").Single(b => b.TextContent.Trim() == "Bereinigen").Click();

        seite.WaitForAssertion(() => Assert.That(handler.BereinigungsAufrufe, Is.EqualTo(1)));
        seite.WaitForAssertion(() => Assert.That(handler.LadeAufrufe, Is.EqualTo(2)));
    }
}
