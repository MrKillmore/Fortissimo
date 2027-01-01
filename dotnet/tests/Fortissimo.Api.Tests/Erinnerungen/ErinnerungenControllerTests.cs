using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Erinnerungen;

// Portiert aus erinnerungen.controller.ts: keine Ressourcen-Wurzel ausser "erinnerungen",
// Rollen ADMINISTRATOR/VERWALTUNG, beide POST-Endpunkte -> 200 (explizites
// @HttpCode(HttpStatus.OK) im TS-Original, siehe ErinnerungenController).
public class ErinnerungenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int terminartId;
    private int mitgliedsstatusId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("erinnerungen-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var taReq = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new { wert = "Auftritt-Erinnerungen-Ctrl", mindestbesetzung = Array.Empty<object>() });
        var ta = await (await client.SendAsync(taReq)).Content.ReadFromJsonAsync<JsonElement>();
        terminartId = ta.GetProperty("id").GetInt32();

        using var statusReq = Anfrage(HttpMethod.Get, "/stammdaten/mitgliedsstatus", adminToken);
        var status = await (await client.SendAsync(statusReq)).Content.ReadFromJsonAsync<JsonElement>();
        mitgliedsstatusId = status.EnumerateArray().First().GetProperty("id").GetInt32();
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string token, object? rumpf = null)
    {
        var req = new HttpRequestMessage(methode, pfad);
        if (rumpf is not null) req.Content = JsonContent.Create(rumpf);
        req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    private async Task<int> NeuerTermin(string bezeichnung, string? zusageAblaufdatum = "2027-06-01")
    {
        using var req = Anfrage(HttpMethod.Post, "/termine", adminToken, new { bezeichnung, datum = "2026-06-01", terminartId, zusageAblaufdatum });
        var t = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        return t.GetProperty("id").GetInt32();
    }

    private async Task<int> NeuesMitglied(string nachname)
    {
        using var req = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "Erinnerung", nachname, mitgliedsstatusId });
        var m = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        return m.GetProperty("id").GetInt32();
    }

    private async Task NeueZusage(int terminId, int mitgliedId)
    {
        using var req = Anfrage(HttpMethod.Post, $"/termine/{terminId}/zusagen", adminToken, new { mitgliedId });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }

    // --- Rollen ---

    [Test]
    public async Task Jetzt_ohne_Token_liefert_401()
    {
        var r = await client.PostAsync("/erinnerungen/jetzt", null);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Jetzt_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-erinnerungen@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Post, "/erinnerungen/jetzt", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task FuerTermin_ohne_Token_liefert_401()
    {
        var r = await client.PostAsync("/erinnerungen/termin/1", null);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task FuerTermin_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-erinnerungen-termin@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Post, "/erinnerungen/termin/1", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    // --- Verhalten ---

    [Test]
    public async Task Jetzt_liefert_200_mit_Zusagen_und_Termin_Zusammenfassung()
    {
        var terminId = await NeuerTermin("Jetzt-Lauf");
        var mitgliedId = await NeuesMitglied($"Jetzt-{Guid.NewGuid():N}");
        await NeueZusage(terminId, mitgliedId);

        using var req = Anfrage(HttpMethod.Post, "/erinnerungen/jetzt", adminToken);
        var r = await client.SendAsync(req);

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("zusagen").GetProperty("mitglieder").GetInt32(), Is.GreaterThanOrEqualTo(1));
        Assert.That(j.GetProperty("zusagen").GetProperty("zusagen").GetInt32(), Is.GreaterThanOrEqualTo(1));
        Assert.That(j.GetProperty("termine").TryGetProperty("termine", out _), Is.True);
        Assert.That(j.GetProperty("termine").TryGetProperty("empfaenger", out _), Is.True);
    }

    [Test]
    public async Task FuerTermin_liefert_200_und_mahnt_nur_die_Zusager_dieses_Termins()
    {
        var terminA = await NeuerTermin("Fuer-Termin-A");
        var terminB = await NeuerTermin("Fuer-Termin-B");
        var mitgliedA = await NeuesMitglied($"FuerTerminA-{Guid.NewGuid():N}");
        var mitgliedB = await NeuesMitglied($"FuerTerminB-{Guid.NewGuid():N}");
        await NeueZusage(terminA, mitgliedA);
        await NeueZusage(terminB, mitgliedB);

        using var req = Anfrage(HttpMethod.Post, $"/erinnerungen/termin/{terminA}", adminToken);
        var r = await client.SendAsync(req);

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("zusagen").GetProperty("mitglieder").GetInt32(), Is.EqualTo(1));
        Assert.That(j.GetProperty("zusagen").GetProperty("zusagen").GetInt32(), Is.EqualTo(1));
    }
}
