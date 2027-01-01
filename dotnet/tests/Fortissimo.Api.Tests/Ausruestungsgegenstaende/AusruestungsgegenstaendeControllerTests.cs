using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Ausruestungsgegenstaende;

public class AusruestungsgegenstaendeControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int ausruestungstypId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("ausruestungsgegenstaende-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var stammdaten = Anfrage(HttpMethod.Get, "/stammdaten/ausruestungstypen", adminToken);
        var werte = await (await client.SendAsync(stammdaten)).Content.ReadFromJsonAsync<JsonElement>();
        ausruestungstypId = werte[0].GetProperty("id").GetInt32();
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
        var r = await client.GetAsync("/ausruestungsgegenstaende");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-ausruestung@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/ausruestungsgegenstaende", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Post_liefert_201()
    {
        using var req = Anfrage(HttpMethod.Post, "/ausruestungsgegenstaende", adminToken, new { ausruestungstypId, inventarnummer = "INV-201" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("inventarnummer").GetString(), Is.EqualTo("INV-201"));
        Assert.That(j.GetProperty("ausgemustert").GetBoolean(), Is.False);
    }

    [Test]
    public async Task Post_ohne_ausruestungstypId_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/ausruestungsgegenstaende", adminToken, new { });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Get_id_liefert_200_get_unbekannte_id_liefert_404()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/ausruestungsgegenstaende", adminToken, new { ausruestungstypId });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var get = Anfrage(HttpMethod.Get, $"/ausruestungsgegenstaende/{id}", adminToken);
        Assert.That((await client.SendAsync(get)).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var getUnbekannt = Anfrage(HttpMethod.Get, "/ausruestungsgegenstaende/9999", adminToken);
        Assert.That((await client.SendAsync(getUnbekannt)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    // Review-Fund (Stapel 2): dieselbe Luecke wie bei Mitglied.Geburtsdatum - die
    // Service-Tests uebergeben Anschaffungsdatum als .NET-`DateTime` direkt, ohne den
    // JSON-Wire-Roundtrip (Anfrage-Deserialisierung, `ZeitstempelKonvention`,
    // Antwort-Serialisierung) zu durchlaufen. Hier ueber die echte HTTP-Pipeline.
    [Test]
    public async Task Anschaffungsdatum_uebersteht_den_JSON_Wire_Roundtrip()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/ausruestungsgegenstaende", adminToken,
            new { ausruestungstypId, anschaffungsdatum = "2020-03-17" });
        var angelegtAntwort = await client.SendAsync(anlegen);
        Assert.That(angelegtAntwort.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var angelegt = await angelegtAntwort.Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var get = Anfrage(HttpMethod.Get, $"/ausruestungsgegenstaende/{id}", adminToken);
        var geladen = await (await client.SendAsync(get)).Content.ReadFromJsonAsync<JsonElement>();
        var anschaffungsdatum = DateTime.Parse(geladen.GetProperty("anschaffungsdatum").GetString()!);
        Assert.That(anschaffungsdatum.Date, Is.EqualTo(new DateTime(2020, 3, 17)));
    }

    [Test]
    public async Task Patch_loescht_nullbares_Feld()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/ausruestungsgegenstaende", adminToken, new { ausruestungstypId, auspraegung = "Groesse M" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/ausruestungsgegenstaende/{id}", adminToken, new { auspraegung = (string?)null });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("auspraegung").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public async Task Patch_mit_ausruestungstypId_null_liefert_400()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/ausruestungsgegenstaende", adminToken, new { ausruestungstypId });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/ausruestungsgegenstaende/{id}", adminToken, new { ausruestungstypId = (int?)null });
        Assert.That((await client.SendAsync(patch)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Patch_unbekannten_Ausruestungsgegenstand_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Patch, "/ausruestungsgegenstaende/9999", adminToken, new { auspraegung = "X" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Doppelte_Inventarnummer_liefert_409()
    {
        using var erste = Anfrage(HttpMethod.Post, "/ausruestungsgegenstaende", adminToken, new { ausruestungstypId, inventarnummer = "INV-DOPPELT" });
        Assert.That((await client.SendAsync(erste)).StatusCode, Is.EqualTo(HttpStatusCode.Created));

        using var zweite = Anfrage(HttpMethod.Post, "/ausruestungsgegenstaende", adminToken, new { ausruestungstypId, inventarnummer = "INV-DOPPELT" });
        Assert.That((await client.SendAsync(zweite)).StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }
}
