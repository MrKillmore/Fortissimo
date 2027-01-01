using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Spielauftraege;

/// HTTP-Ebene von backend/src/spielauftraege/spielauftraege.controller.ts.
public class SpielauftraegeControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int terminartId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("spielauftraege-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var taReq = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new { wert = "Hochzeit-Sp", mindestbesetzung = Array.Empty<object>() });
        var ta = await (await client.SendAsync(taReq)).Content.ReadFromJsonAsync<JsonElement>();
        terminartId = ta.GetProperty("id").GetInt32();
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string? token, object? rumpf = null)
    {
        var req = new HttpRequestMessage(methode, pfad);
        if (rumpf is not null) req.Content = JsonContent.Create(rumpf);
        if (token is not null) req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    private async Task<(int TerminId, int KundeId)> NeuerTerminMitKunde(int? preisCent, string bezeichnung = "Hochzeit Schmidt")
    {
        using var kundeReq = Anfrage(HttpMethod.Post, "/kunden", adminToken, new { name = "Kunde " + Guid.NewGuid() });
        var kunde = await (await client.SendAsync(kundeReq)).Content.ReadFromJsonAsync<JsonElement>();
        var kundeId = kunde.GetProperty("id").GetInt32();

        using var terminReq = Anfrage(HttpMethod.Post, "/termine", adminToken, new
        { bezeichnung, datum = "2027-01-01", terminartId, kundeId, preisCent });
        var termin = await (await client.SendAsync(terminReq)).Content.ReadFromJsonAsync<JsonElement>();
        return (termin.GetProperty("id").GetInt32(), kundeId);
    }

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/spielauftraege");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-spielauftraege@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/spielauftraege", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Erzeugt_einen_Spielauftrag_mit_201_auch_bei_kostenlosem_Termin_und_legt_ein_echtes_Pdf_ab()
    {
        // PreisCent 0 ist explizit gesetzt (nicht null) - anders als bei der Rechnung
        // (RechnungenControllerTests.Termin_ohne_Preis_liefert_400) bekommt ein kostenloser
        // Auftritt trotzdem einen Vertrag.
        var (terminId, kundeId) = await NeuerTerminMitKunde(0, "Benefizkonzert Http Test");

        using var createReq = Anfrage(HttpMethod.Post, $"/termine/{terminId}/spielauftrag", adminToken);
        var createResp = await client.SendAsync(createReq);
        Assert.That(createResp.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var spielauftrag = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(spielauftrag.GetProperty("status").GetString(), Is.EqualTo("ERSTELLT"));
        var dateianhangId = spielauftrag.GetProperty("dateianhangId").GetInt32();

        using var findAllReq = Anfrage(HttpMethod.Get, "/spielauftraege", adminToken);
        var alle = await (await client.SendAsync(findAllReq)).Content.ReadFromJsonAsync<JsonElement>();
        var meineZeile = alle.EnumerateArray().Single(e => e.GetProperty("terminId").GetInt32() == terminId);
        Assert.That(meineZeile.GetProperty("termin").GetProperty("bezeichnung").GetString(), Is.EqualTo("Benefizkonzert Http Test"));

        using var downloadReq = Anfrage(HttpMethod.Get, $"/dateianhaenge/{dateianhangId}/download", adminToken);
        var downloadResp = await client.SendAsync(downloadReq);
        Assert.That(downloadResp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var bytes = await downloadResp.Content.ReadAsByteArrayAsync();
        Assert.That(System.Text.Encoding.ASCII.GetString(bytes, 0, 4), Is.EqualTo("%PDF"));

        using var anhangReq = Anfrage(HttpMethod.Get, $"/dateianhaenge/{dateianhangId}", adminToken);
        var anhang = await (await client.SendAsync(anhangReq)).Content.ReadFromJsonAsync<JsonElement>();
        // Seit v3.1.0 traegt der Anhang eine LISTE von Verknuepfungen - das PDF haengt in
        // der Kundenakte UND am Vorgang. Ueber die Wire-Ebene geprueft, nicht nur im
        // Dienst: Der Feldname und die Form sind Teil des Vertrags.
        var verknuepfungen = anhang.GetProperty("verknuepfungen").EnumerateArray()
            .Select(v => (Typ: v.GetProperty("entityType").GetString(), Id: v.GetProperty("entityId").GetInt32()))
            .ToList();
        Assert.That(verknuepfungen, Does.Contain(("Kunde", kundeId)));
        Assert.That(verknuepfungen.Select(v => v.Typ), Does.Contain("Spielauftrag"));
    }

    [Test]
    public async Task Termin_ohne_Preis_liefert_400()
    {
        var (terminId, _) = await NeuerTerminMitKunde(null, "Ohne Preis");
        using var req = Anfrage(HttpMethod.Post, $"/termine/{terminId}/spielauftrag", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Doppeltes_Anlegen_liefert_409()
    {
        var (terminId, _) = await NeuerTerminMitKunde(5000, "Doppelt");
        using var ersteReq = Anfrage(HttpMethod.Post, $"/termine/{terminId}/spielauftrag", adminToken);
        Assert.That((await client.SendAsync(ersteReq)).StatusCode, Is.EqualTo(HttpStatusCode.Created));

        using var zweiteReq = Anfrage(HttpMethod.Post, $"/termine/{terminId}/spielauftrag", adminToken);
        var r = await client.SendAsync(zweiteReq);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task Patch_aendert_den_Status_und_ohne_Rumpf_liefert_400()
    {
        var (terminId, _) = await NeuerTerminMitKunde(5000, "Patch-Test");
        using var createReq = Anfrage(HttpMethod.Post, $"/termine/{terminId}/spielauftrag", adminToken);
        var spielauftrag = await (await client.SendAsync(createReq)).Content.ReadFromJsonAsync<JsonElement>();
        var id = spielauftrag.GetProperty("id").GetInt32();

        using var ohneRumpf = new HttpRequestMessage(HttpMethod.Patch, $"/spielauftraege/{id}");
        ohneRumpf.Headers.Authorization = new("Bearer", adminToken);
        Assert.That((await client.SendAsync(ohneRumpf)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));

        using var patchReq = Anfrage(HttpMethod.Patch, $"/spielauftraege/{id}", adminToken, new { status = "VERSENDET" });
        var patchResp = await client.SendAsync(patchReq);
        Assert.That(patchResp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var aktualisiert = await patchResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(aktualisiert.GetProperty("status").GetString(), Is.EqualTo("VERSENDET"));
    }
}
