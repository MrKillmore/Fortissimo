using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Protokoll;

public class ProtokollControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;

    [OneTimeSetUp] public async Task Setup() { fabrik = await ApiFabrik.Neu("protokoll-controller"); client = fabrik.CreateClient(); }
    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private async Task<string> AdminToken()
    {
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        var t = await r.Content.ReadFromJsonAsync<TokenPaar>();
        return t!.AccessToken;
    }

    /// Legt (einmalig je Testklasse) ein VERWALTUNG-Konto an und liefert dessen Token -
    /// fuer den Rollen-Test, dieselbe Vorgehensweise wie UsersControllerTests.
    private async Task<string> VerwaltungsToken()
    {
        var adminToken = await AdminToken();
        using var anlegen = new HttpRequestMessage(HttpMethod.Post, "/users") { Content = JsonContent.Create(new { email = "protokoll-verwaltung@example.org", passwort = "sicher-genug-123", role = "VERWALTUNG" }) };
        anlegen.Headers.Authorization = new("Bearer", adminToken);
        await client.SendAsync(anlegen);

        var loginR = await client.PostAsJsonAsync("/auth/login", new { email = "protokoll-verwaltung@example.org", password = "sicher-genug-123" });
        var t = await loginR.Content.ReadFromJsonAsync<TokenPaar>();
        return t!.AccessToken;
    }

    private HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string token)
    {
        var req = new HttpRequestMessage(methode, pfad);
        req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    [Test]
    public async Task Liste_enthaelt_Anmeldung_und_Anwendungsstart()
    {
        var token = await AdminToken(); // loest selbst einen "Anmeldung: admin@test.local"-Eintrag aus
        using var req = Anfrage(HttpMethod.Get, "/protokoll", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.ValueKind, Is.EqualTo(JsonValueKind.Array));
        var texte = j.EnumerateArray().Select(e => e.GetProperty("text").GetString()).ToArray();
        Assert.That(texte, Has.Some.EqualTo("Anmeldung: admin@test.local"));
        Assert.That(texte, Has.Some.StartsWith("Anwendung gestartet"));
    }

    [Test]
    public async Task Liste_mit_Stufe_FEHLER_ist_leer()
    {
        var token = await AdminToken();
        using var req = Anfrage(HttpMethod.Get, "/protokoll?stufe=FEHLER", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.EnumerateArray(), Is.Empty);
    }

    [Test]
    public async Task Liste_mit_unbekannter_Stufe_liefert_400_im_Nest_Format()
    {
        var token = await AdminToken();
        using var req = Anfrage(HttpMethod.Get, "/protokoll?stufe=EGAL", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("statusCode").GetInt32(), Is.EqualTo(400));
        Assert.That(j.GetProperty("error").GetString(), Is.EqualTo("Bad Request"));
        Assert.That(j.GetProperty("message").ValueKind, Is.EqualTo(JsonValueKind.Array));
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        // Der Enum-Modelbinder bei [FromQuery] liefert roh "The value 'EGAL' is not valid
        // for Stufe." (kein JSON-Pfad, siehe JsonEinstellungen.Meldung) - ohne die dortige
        // Uebersetzung waere das ein englischer Text im sonst durchgehend deutschen
        // Fehlerformat.
        Assert.That(meldungen, Is.EqualTo(new[] { "stufe hat einen ungültigen Wert" }));
    }

    [Test]
    public async Task Liste_mit_limit_ausserhalb_1_bis_500_liefert_400_mit_deutscher_Meldung()
    {
        var token = await AdminToken();
        using var req = Anfrage(HttpMethod.Get, "/protokoll?limit=501", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Is.EqualTo(new[] { "Limit muss zwischen 1 und 500 liegen" }));
    }

    [Test]
    public async Task Bereinigen_liefert_200_mit_geloescht_0()
    {
        var token = await AdminToken();
        using var req = Anfrage(HttpMethod.Post, "/protokoll/bereinigen", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("geloescht").GetInt32(), Is.EqualTo(0), "alle Eintraege sind frisch, keiner ist faellig");
    }

    [Test]
    public async Task Verwaltung_bekommt_403()
    {
        var token = await VerwaltungsToken();
        using var req = Anfrage(HttpMethod.Get, "/protokoll", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("statusCode").GetInt32(), Is.EqualTo(403));
        Assert.That(j.GetProperty("message").GetString(), Is.EqualTo("Forbidden resource"));
        Assert.That(j.GetProperty("error").GetString(), Is.EqualTo("Forbidden"));
    }

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/protokoll");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
