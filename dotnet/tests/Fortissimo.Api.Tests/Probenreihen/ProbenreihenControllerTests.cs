using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Probenreihen;

public class ProbenreihenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("probenreihen-controller");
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
        var r = await client.GetAsync("/probenreihen");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    // probenreihen.controller.ts: @Roles('ADMINISTRATOR', 'VERWALTUNG') auf Klassenebene - auch GET.
    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-probenreihen@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/probenreihen", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Post_liefert_201()
    {
        using var req = Anfrage(HttpMethod.Post, "/probenreihen", adminToken, new { wert = "Zusatzprobe" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("wert").GetString(), Is.EqualTo("Zusatzprobe"));
    }

    [Test]
    public async Task Post_ohne_wert_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/probenreihen", adminToken, new { });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Post_mit_Wochentag_8_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/probenreihen", adminToken, new { wert = "X", wochentag = 8 });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Patch_aendert_und_liefert_200()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/probenreihen", adminToken, new { wert = "Patch-Probe" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/probenreihen/{id}", adminToken, new { aktiv = false });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("aktiv").GetBoolean(), Is.False);
    }

    [Test]
    public async Task Patch_unbekannte_Probenreihe_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Patch, "/probenreihen/9999", adminToken, new { aktiv = false });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    // Review-Fund (Stapel 1): genau der PATCH-Rumpf, den
    // frontend/src/app/(verwaltung)/probenreihen/page.tsx beim Leeren der vier Felder
    // verschickt (`wochentag: wochentag ? Number(wochentag) : null, startzeit: startzeit
    // || null, endzeit: endzeit || null, probenort: probenort || null`) - alle vier
    // muessen die Spalte tatsaechlich leeren statt den alten Wert stillschweigend zu
    // behalten (dann haette das Formular faelschlich einen Erfolg gemeldet).
    [Test]
    public async Task Patch_mit_dem_Frontend_Rumpf_loescht_alle_vier_nullbaren_Felder()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/probenreihen", adminToken, new
        { wert = "Frontend-Probe", wochentag = 2, startzeit = "19:00", endzeit = "21:00", probenort = "Vereinsheim" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/probenreihen/{id}", adminToken, new
        { wochentag = (int?)null, startzeit = (string?)null, endzeit = (string?)null, probenort = (string?)null });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("wochentag").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(j.GetProperty("startzeit").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(j.GetProperty("endzeit").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(j.GetProperty("probenort").ValueKind, Is.EqualTo(JsonValueKind.Null));

        using var get = Anfrage(HttpMethod.Get, "/probenreihen", adminToken);
        var liste = await (await client.SendAsync(get)).Content.ReadFromJsonAsync<JsonElement>();
        var geladen = liste.EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == id);
        Assert.That(geladen.GetProperty("wochentag").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }
}
