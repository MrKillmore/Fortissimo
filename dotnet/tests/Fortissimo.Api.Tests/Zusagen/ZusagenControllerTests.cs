using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Zusagen;

public class ZusagenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int terminartId;
    private int mitgliedsstatusId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("zusagen-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var taReq = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new { wert = "Hochzeit-Zu", mindestbesetzung = Array.Empty<object>() });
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

    private async Task<int> NeuerTermin(string bezeichnung)
    {
        using var req = Anfrage(HttpMethod.Post, "/termine", adminToken, new { bezeichnung, datum = "2026-06-01", terminartId });
        var t = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        return t.GetProperty("id").GetInt32();
    }

    private async Task<int> NeuesMitglied(string nachname)
    {
        using var req = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "Zusage", nachname, mitgliedsstatusId });
        var m = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        return m.GetProperty("id").GetInt32();
    }

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/termine/1/zusagen");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-zusagen@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/termine/1/zusagen", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Post_liefert_201()
    {
        var terminId = await NeuerTermin("Zusage-Post");
        var mitgliedId = await NeuesMitglied("Post");
        using var req = Anfrage(HttpMethod.Post, $"/termine/{terminId}/zusagen", adminToken, new { mitgliedId });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("status").GetString(), Is.EqualTo("OFFEN"));
    }

    // Beweist nebenbei, dass die verschachtelte Route unter mitglieder/ (dieser
    // Controller traegt kein gemeinsames Praefix) nicht mit MitgliederController
    // kollidiert.
    [Test]
    public async Task Get_fuer_Mitglied_liefert_Termindaten_und_Terminart_Namen()
    {
        var terminId = await NeuerTermin("Zusage-Mitglied");
        var mitgliedId = await NeuesMitglied("Mitgliedsroute");
        using var anlegen = Anfrage(HttpMethod.Post, $"/termine/{terminId}/zusagen", adminToken, new { mitgliedId });
        await client.SendAsync(anlegen);

        using var req = Anfrage(HttpMethod.Get, $"/mitglieder/{mitgliedId}/zusagen", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var liste = await r.Content.ReadFromJsonAsync<JsonElement>();
        var eigene = liste.EnumerateArray().Single(z => z.GetProperty("terminId").GetInt32() == terminId);
        Assert.That(eigene.GetProperty("termin").GetProperty("bezeichnung").GetString(), Is.EqualTo("Zusage-Mitglied"));
        Assert.That(eigene.GetProperty("anwesend").GetBoolean(), Is.False);
    }

    [Test]
    public async Task Get_fuer_unbekanntes_Mitglied_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Get, "/mitglieder/999999/zusagen", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Generieren_ohne_nurSpielterminteilnehmer_liefert_400()
    {
        var terminId = await NeuerTermin("Zusage-Gen-400");
        using var req = Anfrage(HttpMethod.Post, $"/termine/{terminId}/zusagen/generieren", adminToken, new { });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Generieren_legt_Zusagesaetze_an_und_ein_zweiter_Aufruf_ist_gefahrlos()
    {
        var terminId = await NeuerTermin("Zusage-Gen");
        var m1 = await NeuesMitglied("Gen1");
        var m2 = await NeuesMitglied("Gen2");

        using var erster = Anfrage(HttpMethod.Post, $"/termine/{terminId}/zusagen/generieren", adminToken, new { nurSpielterminteilnehmer = false });
        var ersteAntwort = await client.SendAsync(erster);
        // Kein @HttpCode im TS-Original - Nest liefert fuer @Post 201, kein 200.
        Assert.That(ersteAntwort.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var ergebnis1 = await ersteAntwort.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(ergebnis1.GetProperty("angelegt").GetInt32(), Is.GreaterThanOrEqualTo(2));

        using var zweiter = Anfrage(HttpMethod.Post, $"/termine/{terminId}/zusagen/generieren", adminToken, new { nurSpielterminteilnehmer = false });
        var ergebnis2 = await (await client.SendAsync(zweiter)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(ergebnis2.GetProperty("angelegt").GetInt32(), Is.EqualTo(0));
        Assert.That(ergebnis2.GetProperty("bereitsVorhanden").GetInt32(), Is.EqualTo(ergebnis1.GetProperty("angelegt").GetInt32()));
    }

    [Test]
    public async Task Patch_unbekannte_Zusage_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Patch, "/zusagen/9999", adminToken, new { status = "ZUGESAGT" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Patch_mit_ungueltigem_Status_liefert_400()
    {
        var terminId = await NeuerTermin("Zusage-Ungueltig");
        var mitgliedId = await NeuesMitglied("Ungueltig");
        using var anlegen = Anfrage(HttpMethod.Post, $"/termine/{terminId}/zusagen", adminToken, new { mitgliedId });
        var z = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();

        using var patch = Anfrage(HttpMethod.Patch, $"/zusagen/{z.GetProperty("id").GetInt32()}", adminToken, new { status = "SOWAS_GIBTS_NICHT" });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    // Transaktion (Plan 2/Stapel 4): das Loeschen aller Zusagen eines Termins nimmt auch
    // die Erinnerungen mit - hier ueber HTTP end-to-end, ohne die Erinnerungen direkt
    // ansprechen zu koennen (das ist Stapel 5), aber der Aufruf selbst darf nicht an
    // einer verwaisten Fremdschluessel-Referenz scheitern.
    [Test]
    public async Task DeleteAllForTermin_liefert_die_Anzahl_und_raeumt_vollstaendig_auf()
    {
        var terminId = await NeuerTermin("Zusage-DeleteAll");
        var m1 = await NeuesMitglied("D1");
        var m2 = await NeuesMitglied("D2");
        await AnlegenZusage(terminId, m1);
        await AnlegenZusage(terminId, m2);

        using var del = Anfrage(HttpMethod.Delete, $"/termine/{terminId}/zusagen", adminToken);
        var r = await client.SendAsync(del);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        // Der EINE Loeschendpunkt mit Antwortkoerper: Die Oberflaeche meldet "n Zusagen
        // entfernt". `success` ist mit v3.1.31 weggefallen - der Statuscode sagt das schon.
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.TryGetProperty("success", out _), Is.False, "success war NestJS-Erbe");
        Assert.That(j.GetProperty("geloescht").GetInt32(), Is.GreaterThanOrEqualTo(1));

        using var liste = Anfrage(HttpMethod.Get, $"/termine/{terminId}/zusagen", adminToken);
        var uebrig = await (await client.SendAsync(liste)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(uebrig.GetArrayLength(), Is.EqualTo(0));
    }

    private async Task AnlegenZusage(int terminId, int mitgliedId)
    {
        using var req = Anfrage(HttpMethod.Post, $"/termine/{terminId}/zusagen", adminToken, new { mitgliedId });
        await client.SendAsync(req);
    }
}
