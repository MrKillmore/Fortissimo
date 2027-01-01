using System.Net;
using System.Text;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Web.Auth;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Tests.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Bausteine;

/// <summary>
/// Prüft, dass ein angemeldeter Benutzer nach einer Änderung der Anwendung auf „Was ist neu“ geleitet wird – einmal, und nur wenn der Server es sagt.
/// </summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class NeuigkeitenWacheTests : SeitenTestBasis
{
    private sealed class ErneuerungFake : ITokenErneuerung
    {
        public Task<bool> Erneuere() => Task.FromResult(false);
    }

    private sealed class NeuigkeitenHandler(bool zeigen) : HttpMessageHandler
    {
        public int Fragen { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken abbruch)
        {
            Fragen++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($"{{\"zeigen\":{(zeigen ? "true" : "false")}}}", Encoding.UTF8, "application/json"),
            });
        }
    }

    [SetUp]
    public void Neu() => NeuigkeitenWache.Zuruecksetzen();

    private static string Token(int sub)
    {
        static string Teil(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{Teil("{}")}.{Teil($"{{\"sub\":{sub},\"email\":\"zz@example.org\",\"role\":\"MITGLIED\"}}")}.x";
    }

    private NeuigkeitenHandler Rendern(bool zeigen, int benutzer = 1)
    {
        var handler = new NeuigkeitenHandler(zeigen);
        var speicher = new TokenSpeicher(new BrowserSpeicherFake());
        speicher.SetzeZugang(Token(benutzer));
        Services.AddSingleton(speicher);
        Services.AddSingleton(new FortissimoAuthStateProvider(speicher, new ErneuerungFake()));
        Services.AddSingleton(ApiMit(handler));
        Services.GetRequiredService<NavigationManager>().NavigateTo("/mein/termine");
        Render<NeuigkeitenWache>();
        return handler;
    }

    /// <summary>Sagt der Server „zeigen“, landet der Benutzer auf „Was ist neu“.</summary>
    [Test]
    public void Bei_Neuigkeiten_geht_es_auf_Was_ist_neu()
    {
        Rendern(zeigen: true);

        var navigation = Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.EndWith("/changelog"));
    }

    /// <summary>Gibt es nichts Neues, bleibt der Benutzer, wo er ist.</summary>
    [Test]
    public void Ohne_Neuigkeiten_bleibt_alles_wie_es_ist()
    {
        Rendern(zeigen: false);

        Assert.That(Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("/mein/termine"));
    }

    /// <summary>Je Sitzung wird nur einmal gefragt, damit spätere Seitenwechsel nicht umgeleitet werden.</summary>
    [Test]
    public void Gefragt_wird_nur_einmal_je_Benutzer()
    {
        var handler = Rendern(zeigen: true);
        Services.GetRequiredService<NavigationManager>().NavigateTo("/mein/termine");
        Render<NeuigkeitenWache>();

        Assert.Multiple(() =>
        {
            Assert.That(handler.Fragen, Is.EqualTo(1));
            Assert.That(Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("/mein/termine"));
        });
    }
}
