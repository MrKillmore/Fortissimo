using Fortissimo.Web.Tests.Bausteine;
using System.Net;
using Bunit;
using Fortissimo.Web.Auth;
using Fortissimo.Web.Seiten;
using Fortissimo.Web.Tests.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// WICHTIG 7 der Abschlusspruefung: Die Seite hatte bis hierher kein Wiederholungsfeld und
/// keinen Test fuer die erzwungene Abmeldung nach dem Passwortwechsel - ein
/// Funktionsrueckschritt gegenueber der Vorlage (drei Felder statt zwei), siehe
/// PasswortAendern.razor.cs.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class PasswortAendernTests : SeitenTestBasis
{
    /// Antwortet jedem `POST auth/passwort-aendern` mit 204 und zaehlt die Aufrufe - mehr
    /// braucht keiner der beiden Faelle dieser Seite.
    private sealed class ApiHandler : HttpMessageHandler
    {
        public int Aufrufe { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            if (anfrage.Method == HttpMethod.Post && anfrage.RequestUri!.AbsolutePath.EndsWith("auth/passwort-aendern"))
            {
                Aufrufe++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            }

            throw new InvalidOperationException($"Unerwartete Anfrage im Test: {anfrage.Method} {anfrage.RequestUri}");
        }
    }

    private sealed class ErneuerungFake : ITokenErneuerung
    {
        public Task<bool> Erneuere() => Task.FromResult(false);
    }

    private ApiHandler handler = null!;
    private TokenSpeicher tokenSpeicher = null!;
    private BrowserSpeicherFake browserSpeicher = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://test.local/api/") };
        Services.AddSingleton(new Fortissimo.Web.Api.Api(client));

        browserSpeicher = new BrowserSpeicherFake();
        tokenSpeicher = new TokenSpeicher(browserSpeicher);
        Services.AddSingleton(tokenSpeicher);
        Services.AddSingleton(new FortissimoAuthStateProvider(tokenSpeicher, new ErneuerungFake()));
    }

    private static void Ausfuellen(IRenderedComponent<PasswortAendern> cut, string aktuell, string neu, string wiederholung)
    {
        cut.Find("input[autocomplete=current-password]").Change(aktuell);
        cut.FindAll("input[autocomplete=new-password]")[0].Change(neu);
        cut.FindAll("input[autocomplete=new-password]")[1].Change(wiederholung);
    }

    /// Der Kern von WICHTIG 7: Ein Tippfehler im Wiederholungsfeld darf gar nicht erst zum
    /// Server gehen - die Vorlage haette hier drei Felder, die neue Fassung ohne diese
    /// Pruefung nur zwei.
    [Test]
    public void Verhindert_das_Absenden_bei_abweichender_Wiederholung()
    {
        var cut = Render<PasswortAendern>();

        Ausfuellen(cut, "AltesPasswort123", "NeuesPasswort1234", "NeuesPasswort9999");
        cut.Find("form").Submit();

        Assert.That(handler.Aufrufe, Is.EqualTo(0), "Der Server haette gar nicht erst angefragt werden duerfen.");
        Assert.That(cut.Markup, Does.Contain("Die Passwörter stimmen nicht überein"));
    }

    /// Der zweite, bislang fehlende Test dieser Seite: Nach einem gelungenen Wechsel muss
    /// die Sitzung enden (die Token tragen die alte tokenVersion), nicht nur eine
    /// Erfolgsmeldung erscheinen.
    [Test]
    public async Task Meldet_nach_erfolgreichem_Wechsel_ab_und_navigiert_zur_Anmeldeseite()
    {
        await browserSpeicher.Schreibe(TokenSpeicher.SchluesselErneuerung, "test-erneuerungstoken");
        tokenSpeicher.SetzeZugang("test-zugangstoken");

        var cut = Render<PasswortAendern>();
        Ausfuellen(cut, "AltesPasswort123", "NeuesPasswort1234", "NeuesPasswort1234");
        await cut.Find("form").SubmitAsync();

        await cut.WaitForAssertionAsync(() =>
        {
            Assert.That(handler.Aufrufe, Is.EqualTo(1));
            Assert.That(tokenSpeicher.Zugang, Is.Null, "Zugangstoken haette geleert sein muessen");
            Assert.That(Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("/anmelden"));
        });
        Assert.That(await browserSpeicher.Lese(TokenSpeicher.SchluesselErneuerung), Is.Null,
            "Erneuerungstoken haette aus dem Browserspeicher entfernt sein muessen");
    }
}
