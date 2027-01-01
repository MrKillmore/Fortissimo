using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Erziehungsberechtigungen;

public class ErziehungsberechtigungenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int mitgliedsstatusId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("erziehungsberechtigungen-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var stammdaten = Anfrage(HttpMethod.Get, "/stammdaten/mitgliedsstatus", adminToken);
        var werte = await (await client.SendAsync(stammdaten)).Content.ReadFromJsonAsync<JsonElement>();
        mitgliedsstatusId = werte[0].GetProperty("id").GetInt32();
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string token, object? rumpf = null)
    {
        var req = new HttpRequestMessage(methode, pfad);
        if (rumpf is not null) req.Content = JsonContent.Create(rumpf);
        req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    private async Task<int> NeuesMitglied(string vorname)
    {
        using var req = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname, nachname = "Mitglied", mitgliedsstatusId });
        var angelegt = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        return angelegt.GetProperty("id").GetInt32();
    }

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var kindId = await NeuesMitglied("Ohne-Token-Kind");
        var r = await client.GetAsync($"/mitglieder/{kindId}/erziehungsberechtigte");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var kindId = await NeuesMitglied("403-Kind");
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-eltern@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, $"/mitglieder/{kindId}/erziehungsberechtigte", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Anlegen_liefert_201_mit_verschachteltem_Erziehungsberechtigten()
    {
        var kindId = await NeuesMitglied("Anlegen-Kind");
        var elternId = await NeuesMitglied("Anlegen-Eltern");

        using var anlegen = Anfrage(HttpMethod.Post, $"/mitglieder/{kindId}/erziehungsberechtigte", adminToken, new { erziehungsberechtigterId = elternId });
        var antwort = await client.SendAsync(anlegen);
        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await antwort.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("kindId").GetInt32(), Is.EqualTo(kindId));
        Assert.That(j.GetProperty("erziehungsberechtigter").GetProperty("id").GetInt32(), Is.EqualTo(elternId));

        using var liste = Anfrage(HttpMethod.Get, $"/mitglieder/{kindId}/erziehungsberechtigte", adminToken);
        var listeAntwort = await (await client.SendAsync(liste)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(listeAntwort.GetArrayLength(), Is.EqualTo(1));
    }

    [Test]
    public async Task Anlegen_mit_sich_selbst_liefert_400()
    {
        var kindId = await NeuesMitglied("SichSelbst-Kind");
        using var req = Anfrage(HttpMethod.Post, $"/mitglieder/{kindId}/erziehungsberechtigte", adminToken, new { erziehungsberechtigterId = kindId });
        Assert.That((await client.SendAsync(req)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Loeschen_liefert_204()
    {
        var kindId = await NeuesMitglied("Loeschen-Kind");
        var elternId = await NeuesMitglied("Loeschen-Eltern");
        using var anlegen = Anfrage(HttpMethod.Post, $"/mitglieder/{kindId}/erziehungsberechtigte", adminToken, new { erziehungsberechtigterId = elternId });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var loeschen = Anfrage(HttpMethod.Delete, $"/erziehungsberechtigungen/{id}", adminToken);
        var antwort = await client.SendAsync(loeschen);
        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    [Test]
    public async Task Loeschen_einer_unbekannten_Verknuepfung_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Delete, "/erziehungsberechtigungen/9999", adminToken);
        Assert.That((await client.SendAsync(req)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
