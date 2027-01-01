using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Vereinsdaten;

public class VereinsdatenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("vereinsdaten-controller");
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
        var r = await client.GetAsync("/vereinsdaten");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-vereinsdaten@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/vereinsdaten", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Get_als_Verwaltung_liefert_200()
    {
        var verwaltungToken = await Rollen.Token(client, adminToken, "verwaltung-vereinsdaten-get@example.org", Role.VERWALTUNG);
        using var req = Anfrage(HttpMethod.Get, "/vereinsdaten", verwaltungToken);
        Assert.That((await client.SendAsync(req)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Patch_als_Verwaltung_liefert_403()
    {
        var verwaltungToken = await Rollen.Token(client, adminToken, "verwaltung-vereinsdaten-patch@example.org", Role.VERWALTUNG);
        using var req = Anfrage(HttpMethod.Patch, "/vereinsdaten", verwaltungToken, new { name = "X" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Patch_aendert_Felder_und_GET_zeigt_sie_danach()
    {
        using var patch = Anfrage(HttpMethod.Patch, "/vereinsdaten", adminToken, new { strasse = "Hauptstraße 1", ort = "Bremen", umsatzsteuerProzent = 19 });
        var patchResp = await client.SendAsync(patch);
        Assert.That(patchResp.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var get = Anfrage(HttpMethod.Get, "/vereinsdaten", adminToken);
        var geladen = await (await client.SendAsync(get)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(geladen.GetProperty("strasse").GetString(), Is.EqualTo("Hauptstraße 1"));
        Assert.That(geladen.GetProperty("umsatzsteuerProzent").GetInt32(), Is.EqualTo(19));
    }

    [Test]
    public async Task Patch_loescht_ein_nullbares_Feld_ueber_explizites_null()
    {
        using var setzen = Anfrage(HttpMethod.Patch, "/vereinsdaten", adminToken, new { telefon = "0421 123456" });
        await client.SendAsync(setzen);

        using var loeschen = Anfrage(HttpMethod.Patch, "/vereinsdaten", adminToken, new { telefon = (string?)null });
        var r = await client.SendAsync(loeschen);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("telefon").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    // Abweichung von update-vereinsdaten.dto.ts (siehe Bericht): Name ist NOT NULL und lehnt
    // ein explizites null ab, statt es wie die TS-Vorlage ungeprueft durchzureichen.
    [Test]
    public async Task Patch_mit_name_null_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Patch, "/vereinsdaten", adminToken, new { name = (string?)null });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Patch_mit_umsatzsteuerProzent_null_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Patch, "/vereinsdaten", adminToken, new { umsatzsteuerProzent = (int?)null });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Patch_mit_umsatzsteuerProzent_ausserhalb_0_bis_25_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Patch, "/vereinsdaten", adminToken, new { umsatzsteuerProzent = 30 });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Pflichtangaben_meldet_Luecken_und_wird_nach_dem_Pflegen_leer()
    {
        using var vorher = Anfrage(HttpMethod.Get, "/vereinsdaten/pflichtangaben", adminToken);
        var vorherJson = await (await client.SendAsync(vorher)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(vorherJson.GetProperty("fehlend").GetArrayLength(), Is.GreaterThan(0));

        using var patch = Anfrage(HttpMethod.Patch, "/vereinsdaten", adminToken, new
        {
            strasse = "Hauptstraße 1", ort = "Bremen", ustIdNr = "DE123456789", iban = "DE00 0000 0000 0000 0000 00",
        });
        await client.SendAsync(patch);

        using var nachher = Anfrage(HttpMethod.Get, "/vereinsdaten/pflichtangaben", adminToken);
        var nachherJson = await (await client.SendAsync(nachher)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(nachherJson.GetProperty("fehlend").GetArrayLength(), Is.EqualTo(0));
    }

    [Test]
    public async Task Druckvorlagen_lesen_und_aendern()
    {
        using var verwaltungGet = Anfrage(HttpMethod.Get, "/vereinsdaten/druckvorlagen", await Rollen.Token(client, adminToken, "verwaltung-druckvorlagen@example.org", Role.VERWALTUNG));
        Assert.That((await client.SendAsync(verwaltungGet)).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var patch = Anfrage(HttpMethod.Patch, "/vereinsdaten/druckvorlagen/SPIELAUFTRAG", adminToken, new { einleitung = "Sehr geehrte Damen und Herren," });
        var patchResp = await client.SendAsync(patch);
        Assert.That(patchResp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var geaendert = await patchResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(geaendert.GetProperty("dokumentart").GetString(), Is.EqualTo("SPIELAUFTRAG"));
        Assert.That(geaendert.GetProperty("einleitung").GetString(), Is.EqualTo("Sehr geehrte Damen und Herren,"));
    }

    [Test]
    public async Task Druckvorlage_mit_unbekannter_Dokumentart_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Patch, "/vereinsdaten/druckvorlagen/UNBEKANNT", adminToken, new { einleitung = "X" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Druckvorlage_patchen_als_Verwaltung_liefert_403()
    {
        var verwaltungToken = await Rollen.Token(client, adminToken, "verwaltung-druckvorlagen-patch@example.org", Role.VERWALTUNG);
        using var req = Anfrage(HttpMethod.Patch, "/vereinsdaten/druckvorlagen/RECHNUNG", verwaltungToken, new { einleitung = "X" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    // Begruendet die Reihenfolge innerhalb des Stapels ("vereinsdaten referenziert einen
    // Dateianhang fuer das Logo"): ein hochgeladener Anhang laesst sich als Logo eintragen und
    // erscheint danach unveraendert in GET /vereinsdaten.
    [Test]
    public async Task LogoDateianhangId_kann_auf_einen_hochgeladenen_Dateianhang_gesetzt_werden()
    {
        using var kategorienReq = Anfrage(HttpMethod.Get, "/stammdaten/dateikategorien", adminToken);
        var kategorien = await (await client.SendAsync(kategorienReq)).Content.ReadFromJsonAsync<JsonElement>();
        var kategorieId = kategorien.EnumerateArray().First(w => w.GetProperty("wert").GetString() == "Foto").GetProperty("id").GetInt32();

        using var form = new MultipartFormDataContent
        {
            { new ByteArrayContent([1, 2, 3, 4]), "datei", "logo.png" },
            { new StringContent(kategorieId.ToString()), "kategorieId" },
        };
        using var upload = new HttpRequestMessage(HttpMethod.Post, "/dateianhaenge") { Content = form };
        upload.Headers.Authorization = new("Bearer", adminToken);
        var hochgeladen = await (await client.SendAsync(upload)).Content.ReadFromJsonAsync<JsonElement>();
        var dateianhangId = hochgeladen.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, "/vereinsdaten", adminToken, new { logoDateianhangId = dateianhangId });
        var patchResp = await client.SendAsync(patch);
        Assert.That(patchResp.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var get = Anfrage(HttpMethod.Get, "/vereinsdaten", adminToken);
        var geladen = await (await client.SendAsync(get)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(geladen.GetProperty("logoDateianhangId").GetInt32(), Is.EqualTo(dateianhangId));
    }

    [Test]
    public async Task LogoDateianhangId_mit_unbekannter_Id_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Patch, "/vereinsdaten", adminToken, new { logoDateianhangId = 999999 });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    /// Die Fusszeile ist der Länge nach begrenzt - nicht technisch, sondern weil der Fuss
    /// eines Briefes ein schmaler Streifen ist: Was dort nicht mehr hineinpasst, schiebt
    /// den Brieftext nach oben.
    [Test]
    public async Task Patch_mit_zu_langer_druckfusszeile_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Patch, "/vereinsdaten", adminToken,
            new { druckfusszeile = new string('x', 501) });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    /// Und die Grenze selbst geht noch durch - eine Ausschlussgrenze waere hier ein
    /// Fehler, den nur ein Test an genau dieser Stelle findet.
    [Test]
    public async Task Patch_mit_genau_500_Zeichen_druckfusszeile_geht_durch()
    {
        using var req = Anfrage(HttpMethod.Patch, "/vereinsdaten", adminToken,
            new { druckfusszeile = new string('x', 500) });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }
}
