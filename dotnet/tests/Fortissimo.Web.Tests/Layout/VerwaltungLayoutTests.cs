using Fortissimo.Web.Tests.Bausteine;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Web.Auth;
using Fortissimo.Web.Layout;
using Fortissimo.Web.Tests.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Layout;

/// Das Layout ist die Klammer: Wache, Seitenleiste, Rumpf. Geprueft wird, dass die
/// Klammer haelt - die Gliederung selbst prueft VerwaltungNavigationTests.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class VerwaltungLayoutTests : SeitenTestBasis
{
    private sealed class ErneuerungFake : ITokenErneuerung
    {
        public Task<bool> Erneuere() => Task.FromResult(false);
    }

    /// Beantwortet alles mit 204. Der `Sidebarfuss` am Fuss der Schublade fragt beim
    /// Rendern GET /version ab; ohne registrierten `Api` kaeme das Layout gar nicht erst
    /// zustande. Was er dann anzeigt, prueft SidebarfussTests - hier geht es nur darum,
    /// dass die Klammer haelt.
    private sealed class StummerHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NoContent));
    }

    private IRenderedComponent<VerwaltungLayout> Gerendert(Role rolle)
    {
        Services.AddSingleton<AuthenticationStateProvider>(new RollenFake(rolle));
        Services.AddSingleton(new Fortissimo.Web.Api.Api(
            new HttpClient(new StummerHandler()) { BaseAddress = new Uri("http://test.local/api/") }));
        var speicher = new TokenSpeicher(new BrowserSpeicherFake());
        Services.AddSingleton(speicher);
        Services.AddSingleton(new FortissimoAuthStateProvider(speicher, new ErneuerungFake()));

        return Render<VerwaltungLayout>(p => p
            .Add(l => l.Body, (RenderFragment)(b => b.AddMarkupContent(0, "<p id=\"inhalt\">Seite</p>"))));
    }

    [Test]
    public void Verwaltung_sieht_Seitenleiste_und_Inhalt()
    {
        var cut = Gerendert(Role.VERWALTUNG);

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("#inhalt"), Has.Count.EqualTo(1)));
        Assert.That(cut.FindAll("aside.mud-drawer"), Has.Count.EqualTo(1));
    }

    /// Der Umschalter ist auf dem Telefon der einzige Weg zur Navigation und traegt nur
    /// ein Symbol - ohne aria-label waere er fuer ein Vorleseprogramm namenlos.
    ///
    /// Die Beschriftung haengt seit Befund B-01 an der Breite: unterhalb von Md oeffnet der
    /// Knopf die Schublade ("Navigation öffnen"), darueber klappt er die feste Leiste ein
    /// oder aus. Geprueft wird deshalb der gemeinsame Anfang, nicht der genaue Wortlaut.
    [Test]
    public void Der_Umschalter_der_Seitenleiste_ist_beschriftet()
    {
        var cut = Gerendert(Role.VERWALTUNG);

        var knoepfe = cut.FindAll("button[aria-label^='Navigation ']");
        Assert.That(knoepfe, Is.Not.Empty);
    }

    /// Das Gate sitzt um das ganze Layout, nicht nur um den Rumpf: Ein Mitglied darf auch
    /// die Seitenleiste nicht zu sehen bekommen.
    [Test]
    public void Mitglied_sieht_weder_Leiste_noch_Inhalt()
    {
        var cut = Gerendert(Role.MITGLIED);

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("#inhalt"), Is.Empty));
        Assert.That(cut.FindAll("aside.mud-drawer"), Is.Empty);
    }
}
