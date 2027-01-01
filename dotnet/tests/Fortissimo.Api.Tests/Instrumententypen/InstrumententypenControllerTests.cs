using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Instrumententypen;

public class InstrumententypenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("instrumententypen-controller");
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

    private async Task<int> VortragsartId(string wert)
    {
        using var req = Anfrage(HttpMethod.Get, "/stammdaten/vortragsarten", adminToken);
        var j = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        return j.EnumerateArray().Single(w => w.GetProperty("wert").GetString() == wert).GetProperty("id").GetInt32();
    }

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/instrumententypen");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-instrumententypen@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/instrumententypen", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Post_liefert_201_mit_verschachtelten_Vortragsarten()
    {
        var marschId = await VortragsartId("Marsch");
        using var req = Anfrage(HttpMethod.Post, "/instrumententypen", adminToken, new { wert = "Piccolo", vortragsartIds = new[] { marschId } });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var vortragsarten = j.GetProperty("vortragsarten").EnumerateArray().ToArray();
        Assert.That(vortragsarten, Has.Length.EqualTo(1));
        Assert.That(vortragsarten[0].GetProperty("vortragsartId").GetInt32(), Is.EqualTo(marschId));
        Assert.That(vortragsarten[0].GetProperty("instrumententypId").GetInt32(), Is.EqualTo(j.GetProperty("id").GetInt32()));
    }

    [Test]
    public async Task Post_ohne_vortragsartIds_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/instrumententypen", adminToken, new { wert = "Piccolo" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Post_mit_erfundener_Vortragsart_Id_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/instrumententypen", adminToken, new { wert = "Piccolo", vortragsartIds = new[] { 999999 } });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    // Trap-Regression (nested-response-roundtrip-validation-bug): eine GET-Antwort darf sich
    // nie unveraendert als PATCH-Rumpf verwenden lassen. Hier konkret: das GET-Feld
    // "vortragsarten" (verschachtelte {instrumententypId, vortragsartId}-Zeilen) muss die
    // strenge Feldpruefung des PATCH-DTOs (das nur die flache "vortragsartIds" kennt) ablehnen.
    [Test]
    public async Task Verschachtelte_GET_Antwort_laesst_sich_nicht_unveraendert_ins_PATCH_zurueckschicken()
    {
        var marschId = await VortragsartId("Marsch");
        using var anlegen = Anfrage(HttpMethod.Post, "/instrumententypen", adminToken, new { wert = "Piccolo", vortragsartIds = new[] { marschId } });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/instrumententypen/{id}", adminToken, angelegt);
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Has.Some.Contains("darf nicht angegeben werden"));
    }

    // Praeziser als der Test oben: nicht nur "irgendein unbekanntes Feld" (dort waere schon
    // "id" allein hinreichend), sondern gezielt der GET-Feldname "vortragsarten" selbst -
    // das PATCH-DTO kennt nur die flache "vortragsartIds".
    [Test]
    public async Task Patch_mit_dem_GET_Feldnamen_vortragsarten_wird_abgelehnt()
    {
        var marschId = await VortragsartId("Marsch");
        using var anlegen = Anfrage(HttpMethod.Post, "/instrumententypen", adminToken, new { wert = "Piccolo", vortragsartIds = new[] { marschId } });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();
        var vortragsarten = angelegt.GetProperty("vortragsarten");

        using var patch = Anfrage(HttpMethod.Patch, $"/instrumententypen/{id}", adminToken, new { vortragsarten });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Does.Contain("vortragsarten darf nicht angegeben werden"));
    }

    [Test]
    public async Task Patch_ersetzt_die_Vortragsart_Eignung_und_liefert_200()
    {
        var marschId = await VortragsartId("Marsch");
        var konzertId = await VortragsartId("Konzert");
        using var anlegen = Anfrage(HttpMethod.Post, "/instrumententypen", adminToken, new { wert = "Klarinette", vortragsartIds = new[] { marschId } });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/instrumententypen/{id}", adminToken, new { vortragsartIds = new[] { konzertId } });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var vortragsarten = j.GetProperty("vortragsarten").EnumerateArray().ToArray();
        Assert.That(vortragsarten, Has.Length.EqualTo(1));
        Assert.That(vortragsarten[0].GetProperty("vortragsartId").GetInt32(), Is.EqualTo(konzertId));
    }

    [Test]
    public async Task Patch_unbekannter_Instrumententyp_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Patch, "/instrumententypen/9999", adminToken, new { aktiv = false });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
