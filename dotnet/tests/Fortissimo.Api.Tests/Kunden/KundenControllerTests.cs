using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Kunden;

public class KundenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("kunden-controller");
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
        var r = await client.GetAsync("/kunden");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-kunden@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/kunden", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Post_liefert_201_mit_Default_Status()
    {
        using var req = Anfrage(HttpMethod.Post, "/kunden", adminToken, new { name = "Test-Kunde-201" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("status").GetString(), Is.EqualTo("ERSTANFRAGE"));
    }

    [Test]
    public async Task Post_ohne_name_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/kunden", adminToken, new { });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Post_mit_ungueltiger_Email_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/kunden", adminToken, new { name = "X", email = "keine-email" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Get_id_liefert_200_get_unbekannte_id_liefert_404()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/kunden", adminToken, new { name = "Get-Kunde" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var get = Anfrage(HttpMethod.Get, $"/kunden/{id}", adminToken);
        Assert.That((await client.SendAsync(get)).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var getUnbekannt = Anfrage(HttpMethod.Get, "/kunden/9999", adminToken);
        Assert.That((await client.SendAsync(getUnbekannt)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Patch_aendert_status_und_loescht_nullbares_Feld()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/kunden", adminToken, new { name = "Patch-Kunde", email = "kontakt@example.org" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/kunden/{id}", adminToken, new { status = "KUNDE", email = (string?)null });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("status").GetString(), Is.EqualTo("KUNDE"));
        Assert.That(j.GetProperty("email").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public async Task Patch_mit_status_null_liefert_400()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/kunden", adminToken, new { name = "Status-Kunde" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/kunden/{id}", adminToken, new { status = (string?)null });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Patch_unbekannter_Kunde_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Patch, "/kunden/9999", adminToken, new { name = "X" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>An administrator can preview and delete a customer.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Loeschen_entfernt_den_Kunden()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/kunden", adminToken, new { name = "Zum-Loeschen" });
        var id = (await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        using var vorschau = Anfrage(HttpMethod.Get, $"/kunden/{id}/loeschvorschau", adminToken);
        var v = await (await client.SendAsync(vorschau)).Content.ReadFromJsonAsync<JsonElement>();
        using var loeschen = Anfrage(HttpMethod.Delete, $"/kunden/{id}", adminToken);
        var r = await client.SendAsync(loeschen);
        using var danach = Anfrage(HttpMethod.Get, $"/kunden/{id}", adminToken);

        Assert.Multiple(async () =>
        {
            Assert.That(v.GetProperty("loeschbar").GetBoolean(), Is.True);
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That((await client.SendAsync(danach)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    /// <summary>A member must not delete customers.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Delete_als_Mitglied_liefert_403()
    {
        var token = await Rollen.Token(client, adminToken, "mitglied-kunden-del@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Delete, "/kunden/1", token);
        Assert.That((await client.SendAsync(req)).StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }
}
