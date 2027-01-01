using System.Net;
using System.Net.Http.Json;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Protokoll;

namespace Fortissimo.Web.Tests.Api;

/// Die Abfrage baut den Querystring von Hand - deshalb ein Test, der die tatsaechlich
/// gesendete Adresse mitschreibt. Ein falscher Parametername faellt sonst erst am
/// laufenden Server auf, wo der Filter stillschweigend nicht greift (der
/// [FromQuery]-Binder baut auch ohne passende Parameter eine leere Instanz).
public class ApiProtokollTests
{
    private sealed class Mitschreiber : HttpMessageHandler
    {
        public Uri? Adresse { get; private set; }
        public HttpMethod? Verfahren { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            Adresse = anfrage.RequestUri;
            Verfahren = anfrage.Method;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new List<ProtokollEintragDto>(), options: JsonVertrag.Optionen),
            });
        }
    }

    private static (Fortissimo.Web.Api.Api Api, Mitschreiber Handler) Aufbau()
    {
        var handler = new Mitschreiber();
        return (new Fortissimo.Web.Api.Api(
            new HttpClient(handler) { BaseAddress = new Uri("http://test.local/api/") }), handler);
    }

    [Test]
    public async Task Ohne_Filter_geht_nur_das_Limit_mit()
    {
        var (api, handler) = Aufbau();

        await api.Protokoll(null, null, null, 500);

        Assert.That(handler.Adresse!.PathAndQuery, Is.EqualTo("/api/protokoll?limit=500"));
    }

    /// Die Enum-Namen gehen unveraendert ueber die Leitung - so bindet sie der Server
    /// (Npgsql-Labels, siehe Enums.cs).
    [Test]
    public async Task Stufe_und_Bereich_gehen_als_Namen_mit()
    {
        var (api, handler) = Aufbau();

        await api.Protokoll(ProtokollStufe.WARNUNG, ProtokollBereich.MAIL, null, 500);

        Assert.That(handler.Adresse!.PathAndQuery,
            Is.EqualTo("/api/protokoll?limit=500&stufe=WARNUNG&bereich=MAIL"));
    }

    /// Die Suche geht an den Server, weil sie auch die Details durchsuchen muss - die
    /// Tabelle kann das nicht (sie sucht nur ueber sichtbare Spalten, und Details ist
    /// vorgabeweise verborgen). Leerraum zaehlt nicht als Suche, und Sonderzeichen muessen
    /// kodiert werden, sonst zerreisst ein "&" die Abfrage.
    [TestCase("  ", "/api/protokoll?limit=500")]
    [TestCase("Smtp Fehler&x", "/api/protokoll?limit=500&suche=Smtp%20Fehler%26x")]
    [TestCase("  Zeitüberschreitung  ", "/api/protokoll?limit=500&suche=Zeit%C3%BCberschreitung")]
    public async Task Die_Suche_geht_getrimmt_und_kodiert_mit(string eingabe, string erwartet)
    {
        var (api, handler) = Aufbau();

        await api.Protokoll(null, null, eingabe, 500);

        Assert.That(handler.Adresse!.PathAndQuery, Is.EqualTo(erwartet));
    }

    /// Der Server antwortet mit `{ statusCode, message }` - die Oberflaeche muss daraus
    /// einen ApiFehler mit der Servermeldung machen, nicht eine rohe Ausnahme. Das ist der
    /// Fall, den eine Verwaltungskraft auf dieser Seite tatsaechlich sieht (403).
    [Test]
    public void Ein_Fehlerstatus_wird_zum_ApiFehler()
    {
        var handler = new FehlerHandler();
        var api = new Fortissimo.Web.Api.Api(
            new HttpClient(handler) { BaseAddress = new Uri("http://test.local/api/") });

        var fehler = Assert.ThrowsAsync<Fortissimo.Web.Api.ApiFehler>(() => api.Protokoll(null, null, null, 500));
        Assert.That(fehler!.StatusCode, Is.EqualTo(403));
        Assert.That(fehler.Message, Is.EqualTo("Dafür fehlt dir die Berechtigung."));
    }

    private sealed class FehlerHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = new StringContent("""{"statusCode":403,"message":"Dafür fehlt dir die Berechtigung.","error":"Forbidden"}"""),
            });
    }
}
