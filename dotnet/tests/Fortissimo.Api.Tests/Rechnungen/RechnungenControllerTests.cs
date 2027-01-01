using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Rechnungen;

/// HTTP-Ebene von backend/src/rechnungen/rechnungen.controller.ts. Die Fachlogik (Steuer,
/// Ablage in der Kundenakte) ist bereits ueber RechnungenServiceTests/SteuerTests bewiesen -
/// hier geht es um Routen, Rollen, Statuscodes und den Beweis, dass am Ende ein echtes PDF
/// in der Kundenakte liegt.
public class RechnungenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int terminartId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("rechnungen-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var taReq = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new { wert = "Hochzeit-Re", mindestbesetzung = Array.Empty<object>() });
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

    private async Task<(int TerminId, int KundeId)> NeuerTerminMitKundeUndPreis(int preisCent, string bezeichnung = "Hochzeit Schmidt")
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
        var r = await client.GetAsync("/rechnungen");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-rechnungen@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/rechnungen", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Erzeugt_eine_Rechnung_mit_201_legt_ein_echtes_Pdf_in_der_Kundenakte_ab()
    {
        var (terminId, kundeId) = await NeuerTerminMitKundeUndPreis(10000, "Rechnung Http Test");

        using var createReq = Anfrage(HttpMethod.Post, $"/termine/{terminId}/rechnung", adminToken);
        var createResp = await client.SendAsync(createReq);
        Assert.That(createResp.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var rechnung = await createResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(rechnung.GetProperty("bruttoCent").GetInt32(), Is.EqualTo(10000));
        Assert.That(rechnung.GetProperty("steuersatzProzent").GetInt32(), Is.EqualTo(7));
        Assert.That(rechnung.GetProperty("steuerbetragCent").GetInt32(), Is.EqualTo(654));
        var dateianhangId = rechnung.GetProperty("dateianhangId").GetInt32();

        using var findAllReq = Anfrage(HttpMethod.Get, "/rechnungen", adminToken);
        var alle = await (await client.SendAsync(findAllReq)).Content.ReadFromJsonAsync<JsonElement>();
        var meineZeile = alle.EnumerateArray().Single(e => e.GetProperty("terminId").GetInt32() == terminId);
        Assert.That(meineZeile.GetProperty("termin").GetProperty("bezeichnung").GetString(), Is.EqualTo("Rechnung Http Test"));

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
        Assert.That(verknuepfungen.Select(v => v.Typ), Does.Contain("Rechnung"));
    }

    [Test]
    public async Task Termin_ohne_Preis_liefert_400()
    {
        var (terminId, _) = await NeuerTerminMitKundeUndPreis(0, "Ohne Preis");
        using var req = Anfrage(HttpMethod.Post, $"/termine/{terminId}/rechnung", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Doppeltes_Anlegen_liefert_409()
    {
        var (terminId, _) = await NeuerTerminMitKundeUndPreis(5000, "Doppelt");
        using var ersteReq = Anfrage(HttpMethod.Post, $"/termine/{terminId}/rechnung", adminToken);
        Assert.That((await client.SendAsync(ersteReq)).StatusCode, Is.EqualTo(HttpStatusCode.Created));

        using var zweiteReq = Anfrage(HttpMethod.Post, $"/termine/{terminId}/rechnung", adminToken);
        var r = await client.SendAsync(zweiteReq);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task Patch_aendert_den_Status_und_ohne_Rumpf_liefert_400()
    {
        var (terminId, _) = await NeuerTerminMitKundeUndPreis(5000, "Patch-Test");
        using var createReq = Anfrage(HttpMethod.Post, $"/termine/{terminId}/rechnung", adminToken);
        var rechnung = await (await client.SendAsync(createReq)).Content.ReadFromJsonAsync<JsonElement>();
        var id = rechnung.GetProperty("id").GetInt32();

        using var ohneRumpf = new HttpRequestMessage(HttpMethod.Patch, $"/rechnungen/{id}");
        ohneRumpf.Headers.Authorization = new("Bearer", adminToken);
        Assert.That((await client.SendAsync(ohneRumpf)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));

        using var patchReq = Anfrage(HttpMethod.Patch, $"/rechnungen/{id}", adminToken, new { status = "BEZAHLT" });
        var patchResp = await client.SendAsync(patchReq);
        Assert.That(patchResp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var aktualisiert = await patchResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(aktualisiert.GetProperty("status").GetString(), Is.EqualTo("BEZAHLT"));
    }
}
