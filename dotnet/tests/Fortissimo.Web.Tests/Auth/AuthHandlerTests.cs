using Fortissimo.Web.Tests.Bausteine;
using System.Net;
using System.Net.Http.Json;
using Fortissimo.Web.Auth;

namespace Fortissimo.Web.Tests.Auth;

/// Der Weiterleiter ist die einzige Stelle, an der die Oberflaeche ein abgelaufenes Token
/// bemerkt. Geht sie hier schief, sieht ein Mitglied nach fuenfzehn Minuten grundlos eine
/// Fehlermeldung - oder die Oberflaeche laeuft in eine Erneuerungsschleife.
public class AuthHandlerTests
{
    /// Zaehlt Anfragen mit und antwortet nach einem vorgegebenen Drehbuch.
    private sealed class Drehbuch(params HttpStatusCode[] antworten) : HttpMessageHandler
    {
        public List<string?> Koepfe { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            Koepfe.Add(anfrage.Headers.Authorization?.Parameter);
            var stand = antworten[Math.Min(Koepfe.Count - 1, antworten.Length - 1)];
            return Task.FromResult(new HttpResponseMessage(stand));
        }
    }

    private sealed class ErneuerungFake(bool erfolg, TokenSpeicher speicher) : ITokenErneuerung
    {
        public int Aufrufe { get; private set; }

        public Task<bool> Erneuere()
        {
            Aufrufe++;
            if (erfolg) speicher.SetzeZugang("neu");
            return Task.FromResult(erfolg);
        }
    }

    private static TokenSpeicher Speicher(string? zugang = "alt")
    {
        var s = new TokenSpeicher(new BrowserSpeicherFake());
        if (zugang is not null) s.SetzeZugang(zugang);
        return s;
    }

    [Test]
    public async Task Setzt_das_Zugangstoken_in_den_Kopf()
    {
        var drehbuch = new Drehbuch(HttpStatusCode.OK);
        using var client = Client(drehbuch, Speicher(), out _);

        await client.GetAsync("mein/termine");

        Assert.That(drehbuch.Koepfe, Is.EqualTo(new[] { "alt" }));
    }

    [Test]
    public async Task Erneuert_bei_401_genau_einmal_und_wiederholt_die_Anfrage()
    {
        var drehbuch = new Drehbuch(HttpStatusCode.Unauthorized, HttpStatusCode.OK);
        using var client = Client(drehbuch, Speicher(), out var erneuerung);

        var antwort = await client.GetAsync("mein/termine");

        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(erneuerung.Aufrufe, Is.EqualTo(1));
        Assert.That(drehbuch.Koepfe, Is.EqualTo(new[] { "alt", "neu" }), "Die Wiederholung lief ohne neues Token.");
    }

    /// Antwortet der Server auch mit dem neuen Token mit 401, ist Schluss. Ohne diese
    /// Grenze drehte sich die Oberflaeche endlos.
    [Test]
    public async Task Erneuert_nach_einer_gescheiterten_Wiederholung_nicht_erneut()
    {
        var drehbuch = new Drehbuch(HttpStatusCode.Unauthorized);
        using var client = Client(drehbuch, Speicher(), out var erneuerung);

        var antwort = await client.GetAsync("mein/termine");

        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(erneuerung.Aufrufe, Is.EqualTo(1));
        Assert.That(drehbuch.Koepfe, Has.Count.EqualTo(2));
    }

    /// Die Anmeldung selbst darf keine Erneuerung ausloesen: Ein falsches Passwort ergibt
    /// 401, und das ist eine Antwort, kein abgelaufenes Token.
    [Test]
    public async Task Loest_bei_der_Anmeldung_keine_Erneuerung_aus()
    {
        var drehbuch = new Drehbuch(HttpStatusCode.Unauthorized);
        using var client = Client(drehbuch, Speicher(null), out var erneuerung);

        await client.PostAsJsonAsync("auth/login", new { email = "a@b.de", password = "falsch" });

        Assert.That(erneuerung.Aufrufe, Is.Zero);
    }

    /// Der Passwortwechsel ist kein Anmeldeendpunkt: Er verlangt ein gueltiges Token und
    /// muss bei einem abgelaufenen erneuern duerfen wie jeder andere Endpunkt.
    [Test]
    public async Task Erneuert_beim_Passwortwechsel_sehr_wohl()
    {
        var drehbuch = new Drehbuch(HttpStatusCode.Unauthorized, HttpStatusCode.NoContent);
        using var client = Client(drehbuch, Speicher(), out var erneuerung);

        var antwort = await client.PostAsJsonAsync("auth/passwort-aendern", new { aktuellesPasswort = "a", neuesPasswort = "b" });

        Assert.That(erneuerung.Aufrufe, Is.EqualTo(1));
        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    /// Eine wiederholte Anfrage mit Rumpf darf den Rumpf nicht verlieren: HttpRequestMessage
    /// laesst sich nicht zweimal senden, der Inhalt muss gepuffert und neu gesetzt werden.
    [Test]
    public async Task Behaelt_den_Rumpf_bei_der_Wiederholung()
    {
        var drehbuch = new RumpfDrehbuch();
        using var client = Client(drehbuch, Speicher(), out _);

        await client.PostAsJsonAsync("mein/nachrichten", new { betreff = "Hallo" });

        Assert.That(drehbuch.Ruempfe, Has.Count.EqualTo(2));
        Assert.That(drehbuch.Ruempfe[1], Is.EqualTo(drehbuch.Ruempfe[0]));
    }

    private sealed class RumpfDrehbuch : HttpMessageHandler
    {
        public List<string> Ruempfe { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            Ruempfe.Add(anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct));
            return new HttpResponseMessage(Ruempfe.Count == 1 ? HttpStatusCode.Unauthorized : HttpStatusCode.OK);
        }
    }

    private static HttpClient Client(HttpMessageHandler innen, TokenSpeicher speicher, out ErneuerungFake erneuerung)
    {
        erneuerung = new ErneuerungFake(true, speicher);
        var handler = new AuthHandler(speicher, erneuerung) { InnerHandler = innen };
        return new HttpClient(handler) { BaseAddress = new Uri("http://test.local/api/") };
    }
}
