using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Api.Tests.Nachrichten;

// Portiert aus nachrichten.controller.ts: Rollen ADMINISTRATOR/VERWALTUNG,
// POST /nachrichten -> 201 (kein @HttpCode im TS-Original), POST .../erneut-senden -> 202
// (@HttpCode(ACCEPTED)), POST /nachrichten/bereinigen -> 200 (@HttpCode(OK)).
public class NachrichtenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int mitgliedsstatusId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("nachrichten-controller");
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

    private async Task<T> MitDb<T>(Func<FortissimoDbContext, Task<T>> aktion)
    {
        using var scope = fabrik.Services.CreateScope();
        return await aktion(scope.ServiceProvider.GetRequiredService<FortissimoDbContext>());
    }

    private async Task<int> NeuesMitglied(string namenszusatz)
    {
        using var req = Anfrage(HttpMethod.Post, "/mitglieder", adminToken,
            new { vorname = "Max", nachname = $"Nachrichten-{namenszusatz}", mitgliedsstatusId, email = $"{namenszusatz}@example.org" });
        var antwort = await client.SendAsync(req);
        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        return (await antwort.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static async Task Wartet(Func<Task<bool>> bedingung, string beschreibung, int fristMs = 3000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(fristMs);
        while (!await bedingung())
        {
            if (DateTime.UtcNow > deadline) Assert.Fail($"Bedingung nicht innerhalb von {fristMs}ms erfuellt: {beschreibung}");
            await Task.Delay(25);
        }
    }

    // --- Rollen ---

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/nachrichten");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-nachrichten@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/nachrichten", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    // --- GET ---

    [Test]
    public async Task FindAll_liefert_200()
    {
        await NeueNachricht("Findall");
        using var req = Anfrage(HttpMethod.Get, "/nachrichten", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var liste = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(liste.GetArrayLength(), Is.GreaterThanOrEqualTo(1));
    }

    [Test]
    public async Task FindOne_unbekannt_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Get, "/nachrichten/999999", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task FindOne_liefert_Nachricht_mit_Empfaengern_und_Zustellungen()
    {
        var (id, mitgliedId) = await NeueNachricht("Findone");
        using var req = Anfrage(HttpMethod.Get, $"/nachrichten/{id}", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("id").GetInt32(), Is.EqualTo(id));
        Assert.That(j.GetProperty("empfaenger")[0].GetProperty("mitgliedId").GetInt32(), Is.EqualTo(mitgliedId));
    }

    // --- POST (Create) ---

    private async Task<(int Id, int MitgliedId)> NeueNachricht(string namenszusatz, NachrichtKanal[]? kanaele = null)
    {
        var mitgliedId = await NeuesMitglied(namenszusatz);
        using var req = Anfrage(HttpMethod.Post, "/nachrichten", adminToken, new
        { betreff = $"Betreff-{namenszusatz}", text = "Text.", kanaele = (kanaele ?? [NachrichtKanal.PUSH]).Select(k => k.ToString()), empfaengerMitgliedIds = new[] { mitgliedId } });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        return (j.GetProperty("id").GetInt32(), mitgliedId);
    }

    [Test]
    public async Task Create_liefert_201_und_setzt_den_angemeldeten_Benutzer_als_Absender()
    {
        var mitgliedId = await NeuesMitglied("Create");
        using var req = Anfrage(HttpMethod.Post, "/nachrichten", adminToken, new
        { betreff = "Probe fällt aus", text = "Bitte beachten.", kanaele = new[] { "PUSH", "EMAIL" }, empfaengerMitgliedIds = new[] { mitgliedId } });
        var r = await client.SendAsync(req);

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("betreff").GetString(), Is.EqualTo("Probe fällt aus"));

        var adminUserId = await MitDb(async db => (await db.Users.SingleAsync(u => u.Email == "admin@test.local")).Id);
        Assert.That(j.GetProperty("erstelltVonUserId").GetInt32(), Is.EqualTo(adminUserId));
    }

    [Test]
    public async Task Create_stoesst_den_Versand_im_Hintergrund_an()
    {
        var (id, _) = await NeueNachricht("Versand", [NachrichtKanal.EMAIL]);
        await Wartet(
            async () => await MitDb(db => db.NachrichtZustellungen.AsNoTracking().AnyAsync(z => z.NachrichtId == id && z.Status == ZustellStatus.GESENDET)),
            "Zustellzeile wurde angelegt und verschickt");
    }

    [Test]
    public async Task Create_ohne_Rumpf_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/nachrichten", adminToken, new { });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Create_mit_leeren_Kanaelen_liefert_400()
    {
        var mitgliedId = await NeuesMitglied("LeereKanaele");
        using var req = Anfrage(HttpMethod.Post, "/nachrichten", adminToken,
            new { betreff = "B", text = "T", kanaele = Array.Empty<string>(), empfaengerMitgliedIds = new[] { mitgliedId } });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Create_mit_doppelten_Empfaengern_liefert_400()
    {
        var mitgliedId = await NeuesMitglied("Doppelt");
        using var req = Anfrage(HttpMethod.Post, "/nachrichten", adminToken,
            new { betreff = "B", text = "T", kanaele = new[] { "PUSH" }, empfaengerMitgliedIds = new[] { mitgliedId, mitgliedId } });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Create_ohne_Empfaenger_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/nachrichten", adminToken,
            new { betreff = "B", text = "T", kanaele = new[] { "PUSH" }, empfaengerMitgliedIds = Array.Empty<int>() });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    // --- POST bereinigen ---

    [Test]
    public async Task Bereinigen_liefert_200_mit_Zahl()
    {
        using var req = Anfrage(HttpMethod.Post, "/nachrichten/bereinigen", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("geloescht").GetInt32(), Is.GreaterThanOrEqualTo(0));
    }

    // --- POST erneut-senden ---

    [Test]
    public async Task ErneutSenden_liefert_202_ohne_Rumpf()
    {
        var (id, _) = await NeueNachricht("Erneut", [NachrichtKanal.EMAIL]);
        // Wartet, bis der urspruengliche (Hintergrund-)Versand abgeschlossen ist, sonst
        // greift der 409-Schutz gegen einen parallelen Versand.
        await Wartet(async () => await MitDb(db => db.Nachrichten.AsNoTracking().Where(n => n.Id == id).Select(n => n.ZustellungBeendetAm).SingleAsync()) is not null,
            "der urspruengliche Versand ist abgeschlossen");

        using var req = Anfrage(HttpMethod.Post, $"/nachrichten/{id}/erneut-senden", adminToken);
        var r = await client.SendAsync(req);

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
        Assert.That((await r.Content.ReadAsStringAsync()), Is.Empty);
    }

    [Test]
    public async Task ErneutSenden_unbekannt_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Post, "/nachrichten/999999/erneut-senden", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task ErneutSenden_waehrend_laufendem_Versand_liefert_409()
    {
        var mitgliedId = await NeuesMitglied("LaufenderVersand");
        var id = await MitDb(async db =>
        {
            var n = new Nachricht { Betreff = "B", Text = "T", Kanaele = [NachrichtKanal.EMAIL], ZustellungGestartetAm = DateTime.UtcNow, ZustellungBeendetAm = null };
            db.Nachrichten.Add(n);
            await db.SaveChangesAsync();
            db.NachrichtEmpfaenger.Add(new NachrichtEmpfaenger { NachrichtId = n.Id, MitgliedId = mitgliedId });
            await db.SaveChangesAsync();
            return n.Id;
        });

        using var req = Anfrage(HttpMethod.Post, $"/nachrichten/{id}/erneut-senden", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }
}
