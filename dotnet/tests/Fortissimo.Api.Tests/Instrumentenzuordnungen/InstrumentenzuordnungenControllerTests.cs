using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Instrumentenzuordnungen;

public class InstrumentenzuordnungenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int mitgliedId, vortragsartId, instrumententypId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("instrumentenzuordnungen-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var statusAnfrage = Anfrage(HttpMethod.Get, "/stammdaten/mitgliedsstatus", adminToken);
        var stati = await (await client.SendAsync(statusAnfrage)).Content.ReadFromJsonAsync<JsonElement>();
        var mitgliedsstatusId = stati[0].GetProperty("id").GetInt32();

        using var mitgliedAnfrage = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "Zuordnung", nachname = "Mitglied", mitgliedsstatusId });
        var mitglied = await (await client.SendAsync(mitgliedAnfrage)).Content.ReadFromJsonAsync<JsonElement>();
        mitgliedId = mitglied.GetProperty("id").GetInt32();

        using var vortragsartenAnfrage = Anfrage(HttpMethod.Get, "/stammdaten/vortragsarten", adminToken);
        var vortragsarten = await (await client.SendAsync(vortragsartenAnfrage)).Content.ReadFromJsonAsync<JsonElement>();
        vortragsartId = vortragsarten[0].GetProperty("id").GetInt32();

        using var instrumententypAnfrage = Anfrage(HttpMethod.Post, "/instrumententypen", adminToken, new { wert = "Piccolo", vortragsartIds = new[] { vortragsartId } });
        var instrumententyp = await (await client.SendAsync(instrumententypAnfrage)).Content.ReadFromJsonAsync<JsonElement>();
        instrumententypId = instrumententyp.GetProperty("id").GetInt32();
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
        var r = await client.GetAsync($"/mitglieder/{mitgliedId}/instrumentenzuordnungen");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-zuordnungen@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, $"/mitglieder/{mitgliedId}/instrumentenzuordnungen", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Anlegen_liefert_201_und_Aendern_Loeschen_funktionieren()
    {
        using var anlegen = Anfrage(HttpMethod.Post, $"/mitglieder/{mitgliedId}/instrumentenzuordnungen", adminToken,
            new { vortragsartId, instrumententypId, stimme = 1 });
        var anlegenAntwort = await client.SendAsync(anlegen);
        Assert.That(anlegenAntwort.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var angelegt = await anlegenAntwort.Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/instrumentenzuordnungen/{id}", adminToken, new { stimme = 3 });
        var patchAntwort = await client.SendAsync(patch);
        Assert.That(patchAntwort.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await patchAntwort.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("stimme").GetInt32(), Is.EqualTo(3));

        using var loeschen = Anfrage(HttpMethod.Delete, $"/instrumentenzuordnungen/{id}", adminToken);
        var loeschenAntwort = await client.SendAsync(loeschen);
        Assert.That(loeschenAntwort.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        using var liste = Anfrage(HttpMethod.Get, $"/mitglieder/{mitgliedId}/instrumentenzuordnungen", adminToken);
        var listeAntwort = await (await client.SendAsync(liste)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(listeAntwort.GetArrayLength(), Is.EqualTo(0));
    }

    [Test]
    public async Task Doppelte_Vortragsart_fuer_dasselbe_Mitglied_liefert_409()
    {
        // Eigenes Mitglied statt des gemeinsamen `mitgliedId` aus dem Setup - sonst wuerde
        // dieser Test je nach Ausfuehrungsreihenfolge mit `Anlegen_liefert_201...`
        // kollidieren (beide legen dieselbe Vortragsart-Zuordnung an).
        using var mitgliedAnfrage = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "Doppelt", nachname = "Mitglied", mitgliedsstatusId = await MitgliedsstatusId() });
        var mitglied = await (await client.SendAsync(mitgliedAnfrage)).Content.ReadFromJsonAsync<JsonElement>();
        var eigenesMitgliedId = mitglied.GetProperty("id").GetInt32();

        using var erste = Anfrage(HttpMethod.Post, $"/mitglieder/{eigenesMitgliedId}/instrumentenzuordnungen", adminToken,
            new { vortragsartId, instrumententypId, stimme = 1 });
        Assert.That((await client.SendAsync(erste)).StatusCode, Is.EqualTo(HttpStatusCode.Created));

        using var zweite = Anfrage(HttpMethod.Post, $"/mitglieder/{eigenesMitgliedId}/instrumentenzuordnungen", adminToken,
            new { vortragsartId, instrumententypId, stimme = 2 });
        Assert.That((await client.SendAsync(zweite)).StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    private async Task<int> MitgliedsstatusId()
    {
        using var req = Anfrage(HttpMethod.Get, "/stammdaten/mitgliedsstatus", adminToken);
        var stati = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        return stati[0].GetProperty("id").GetInt32();
    }

    [Test]
    public async Task Patch_mit_stimme_null_liefert_400()
    {
        using var anlegen = Anfrage(HttpMethod.Post, $"/mitglieder/{mitgliedId}/instrumentenzuordnungen", adminToken,
            new { vortragsartId, instrumententypId, stimme = 1 });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/instrumentenzuordnungen/{id}", adminToken, new { stimme = (int?)null });
        Assert.That((await client.SendAsync(patch)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Patch_unbekannte_Zuordnung_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Patch, "/instrumentenzuordnungen/9999", adminToken, new { stimme = 1 });
        Assert.That((await client.SendAsync(req)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
