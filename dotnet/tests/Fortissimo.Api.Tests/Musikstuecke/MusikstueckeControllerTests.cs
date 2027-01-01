using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Musikstuecke;

public class MusikstueckeControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int marschId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("musikstuecke-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var vortragsartenReq = Anfrage(HttpMethod.Get, "/stammdaten/vortragsarten", adminToken);
        var vortragsarten = await (await client.SendAsync(vortragsartenReq)).Content.ReadFromJsonAsync<JsonElement>();
        marschId = vortragsarten.EnumerateArray().First(w => w.GetProperty("wert").GetString() == "Marsch").GetProperty("id").GetInt32();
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
        var r = await client.GetAsync("/musikstuecke");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-musikstuecke@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/musikstuecke", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Post_liefert_201()
    {
        using var req = Anfrage(HttpMethod.Post, "/musikstuecke", adminToken, new { titel = "Alte Kameraden", vortragsartId = marschId });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("titel").GetString(), Is.EqualTo("Alte Kameraden"));
        Assert.That(j.GetProperty("repertoire").GetBoolean(), Is.False);
    }

    [Test]
    public async Task Post_ohne_vortragsartId_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/musikstuecke", adminToken, new { titel = "X" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Post_mit_Schwierigkeitsgrad_10_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/musikstuecke", adminToken, new { titel = "X", vortragsartId = marschId, schwierigkeitsgrad = 10 });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Get_id_liefert_200_get_unbekannte_id_liefert_404()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/musikstuecke", adminToken, new { titel = "Get-Stueck", vortragsartId = marschId });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var get = Anfrage(HttpMethod.Get, $"/musikstuecke/{id}", adminToken);
        Assert.That((await client.SendAsync(get)).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var getUnbekannt = Anfrage(HttpMethod.Get, "/musikstuecke/9999", adminToken);
        Assert.That((await client.SendAsync(getUnbekannt)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Patch_loescht_ein_nullbares_Feld_ueber_explizites_null()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/musikstuecke", adminToken, new { titel = "Patch-Stueck", vortragsartId = marschId, komponist = "Carl Teike" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/musikstuecke/{id}", adminToken, new { komponist = (string?)null });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("komponist").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public async Task Patch_mit_vortragsartId_null_liefert_400()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/musikstuecke", adminToken, new { titel = "Pflicht-Stueck", vortragsartId = marschId });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/musikstuecke/{id}", adminToken, new { vortragsartId = (int?)null });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Patch_unbekanntes_Musikstueck_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Patch, "/musikstuecke/9999", adminToken, new { titel = "X" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
