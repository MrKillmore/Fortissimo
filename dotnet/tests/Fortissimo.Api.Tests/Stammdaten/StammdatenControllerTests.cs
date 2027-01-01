using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Stammdaten;

public class StammdatenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("stammdaten-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string token, object? rumpf = null)
    {
        var req = new HttpRequestMessage(methode, pfad);
        if (rumpf is not null) req.Content = JsonContent.Create(rumpf);
        req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/stammdaten");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    // stammdaten.controller.ts: GET ist fuer jede angemeldete Person offen, unabhaengig von der Rolle.
    [Test]
    public async Task Get_ist_fuer_jede_angemeldete_Rolle_offen()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-stammdaten@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/stammdaten", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Get_kategorieKey_liefert_nur_aktive_Werte()
    {
        using var req = Anfrage(HttpMethod.Get, "/stammdaten/anreden", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.ValueKind, Is.EqualTo(JsonValueKind.Array));
        Assert.That(j.EnumerateArray().Select(w => w.GetProperty("wert").GetString()), Does.Contain("Herr"));
    }

    [Test]
    public async Task Get_unbekannte_Kategorie_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Get, "/stammdaten/unbekannt", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    // stammdaten.controller.ts: @Roles('ADMINISTRATOR', 'VERWALTUNG') nur auf Create/Update.
    [Test]
    public async Task Post_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-stammdaten-post@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Post, "/stammdaten/anreden", mitgliedToken, new { wert = "Prof." });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Post_als_Verwaltung_liefert_201()
    {
        var verwaltungToken = await Rollen.Token(client, adminToken, "verwaltung-stammdaten@example.org", Role.VERWALTUNG);
        using var req = Anfrage(HttpMethod.Post, "/stammdaten/anreden", verwaltungToken, new { wert = "Prof." });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("wert").GetString(), Is.EqualTo("Prof."));
    }

    [Test]
    public async Task Post_ohne_wert_liefert_400_mit_deutscher_Meldung()
    {
        using var req = Anfrage(HttpMethod.Post, "/stammdaten/anreden", adminToken, new { });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Does.Contain("Wert ist erforderlich"));
    }

    [Test]
    public async Task Patch_werte_id_aendert_und_liefert_200()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/stammdaten/anreden", adminToken, new { wert = "Ing." });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/stammdaten/werte/{id}", adminToken, new { aktiv = false });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("aktiv").GetBoolean(), Is.False);
    }

    [Test]
    public async Task Patch_unbekannter_Wert_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Patch, "/stammdaten/werte/9999", adminToken, new { aktiv = false });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
