using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Einzelproben;

public class EinzelprobenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int probenreiheId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("einzelproben-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var prReq = Anfrage(HttpMethod.Post, "/probenreihen", adminToken, new { wert = "Hauptprobe-Ez" });
        var pr = await (await client.SendAsync(prReq)).Content.ReadFromJsonAsync<JsonElement>();
        probenreiheId = pr.GetProperty("id").GetInt32();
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
        var r = await client.GetAsync($"/probenreihen/{probenreiheId}/einzelproben");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-einzelproben@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, $"/probenreihen/{probenreiheId}/einzelproben", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Post_liefert_201()
    {
        using var req = Anfrage(HttpMethod.Post, $"/probenreihen/{probenreiheId}/einzelproben", adminToken, new { datum = "2026-09-10" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }

    // Beweis ueber die echte HTTP-Leitung, nicht nur auf Service-Ebene.
    [Test]
    public async Task Datum_uebersteht_den_JSON_Wire_Roundtrip()
    {
        using var anlegen = Anfrage(HttpMethod.Post, $"/probenreihen/{probenreiheId}/einzelproben", adminToken, new { datum = "2026-09-10" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var get = Anfrage(HttpMethod.Get, $"/einzelproben/{id}", adminToken);
        var geladen = await (await client.SendAsync(get)).Content.ReadFromJsonAsync<JsonElement>();
        var datum = DateTime.Parse(geladen.GetProperty("datum").GetString()!);
        Assert.That(datum.Date, Is.EqualTo(new DateTime(2026, 9, 10)));
    }

    [Test]
    public async Task Patch_unbekannte_Einzelprobe_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Patch, "/einzelproben/9999", adminToken, new { probenplan = "X" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Delete_liefert_204()
    {
        using var anlegen = Anfrage(HttpMethod.Post, $"/probenreihen/{probenreiheId}/einzelproben", adminToken, new { datum = "2026-09-11" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var del = Anfrage(HttpMethod.Delete, $"/einzelproben/{id}", adminToken);
        var r = await client.SendAsync(del);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        using var get = Anfrage(HttpMethod.Get, $"/einzelproben/{id}", adminToken);
        Assert.That((await client.SendAsync(get)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Anwesenheit_setzen_und_lesen_ueber_HTTP()
    {
        using var mitgliedStatus = Anfrage(HttpMethod.Get, "/stammdaten/mitgliedsstatus", adminToken);
        var status = await (await client.SendAsync(mitgliedStatus)).Content.ReadFromJsonAsync<JsonElement>();
        var mitgliedsstatusId = status.EnumerateArray().First().GetProperty("id").GetInt32();
        using var mReq = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "Anwesenheit", nachname = "Einzelprobe", mitgliedsstatusId });
        var mitglied = await (await client.SendAsync(mReq)).Content.ReadFromJsonAsync<JsonElement>();
        var mitgliedId = mitglied.GetProperty("id").GetInt32();

        using var anlegen = Anfrage(HttpMethod.Post, $"/probenreihen/{probenreiheId}/einzelproben", adminToken, new { datum = "2026-09-12" });
        var einzelprobe = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var einzelprobeId = einzelprobe.GetProperty("id").GetInt32();

        using var setReq = Anfrage(HttpMethod.Put, $"/einzelproben/{einzelprobeId}/anwesenheit", adminToken, new { mitgliedIds = new[] { mitgliedId } });
        Assert.That((await client.SendAsync(setReq)).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var getReq = Anfrage(HttpMethod.Get, $"/einzelproben/{einzelprobeId}/anwesenheit", adminToken);
        var liste = await (await client.SendAsync(getReq)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(liste.EnumerateArray().Select(e => e.GetInt32()), Is.EquivalentTo(new[] { mitgliedId }));
    }
}
