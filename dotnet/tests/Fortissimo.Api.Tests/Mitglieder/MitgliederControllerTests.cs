using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Mitglieder;

public class MitgliederControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int mitgliedsstatusId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("mitglieder-controller");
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

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/mitglieder");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-mitglieder@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/mitglieder", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Post_liefert_201_mit_minderjaehrig_Feld()
    {
        using var req = Anfrage(HttpMethod.Post, "/mitglieder", adminToken,
            new { vorname = "Post", nachname = "Mitglied", mitgliedsstatusId });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("vorname").GetString(), Is.EqualTo("Post"));
        Assert.That(j.GetProperty("minderjaehrig").GetBoolean(), Is.False);
        Assert.That(j.GetProperty("nimmtAnSpielterminenTeil").GetBoolean(), Is.True);
    }

    [Test]
    public async Task Post_ohne_vorname_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { nachname = "X", mitgliedsstatusId });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Post_mit_doppelter_Mitgliedsnummer_liefert_409()
    {
        using var erste = Anfrage(HttpMethod.Post, "/mitglieder", adminToken,
            new { vorname = "A", nachname = "B", mitgliedsstatusId, mitgliedsnummer = "M-DOPPELT" });
        Assert.That((await client.SendAsync(erste)).StatusCode, Is.EqualTo(HttpStatusCode.Created));

        using var zweite = Anfrage(HttpMethod.Post, "/mitglieder", adminToken,
            new { vorname = "C", nachname = "D", mitgliedsstatusId, mitgliedsnummer = "M-DOPPELT" });
        Assert.That((await client.SendAsync(zweite)).StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task Get_id_liefert_200_get_unbekannte_id_liefert_404()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "Get", nachname = "Mitglied", mitgliedsstatusId });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var get = Anfrage(HttpMethod.Get, $"/mitglieder/{id}", adminToken);
        Assert.That((await client.SendAsync(get)).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using var getUnbekannt = Anfrage(HttpMethod.Get, "/mitglieder/9999", adminToken);
        Assert.That((await client.SendAsync(getUnbekannt)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    // Review-Fund (Stapel 2): alle bisherigen Geburtsdatum-Tests uebergeben ein
    // .NET-`DateTime` direkt an den Service und lesen es genauso zurueck - der Umweg ueber
    // System.Text.Json (Anfrage-Deserialisierung, `ZeitstempelKonvention`,
    // Antwort-Serialisierung) blieb ungeprueft. Dieser Test schickt das Datum als reinen
    // ISO-String ueber die echte HTTP-Pipeline, genau wie es das Formular tut (siehe
    // Pruefstand-Bericht: die dort beobachtete Datumsverstuemmelung war ein
    // Puppeteer-Fill-Artefakt bei einem nativen `&lt;input type=date&gt;`, kein API-Fehler -
    // dieser Test schliesst die Frage jetzt ueber die Wire-Ebene ab, statt sie nur
    // manuell nachvollzogen zu haben).
    [Test]
    public async Task Geburtsdatum_uebersteht_den_JSON_Wire_Roundtrip()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/mitglieder", adminToken,
            new { vorname = "Datums", nachname = "Roundtrip", mitgliedsstatusId, geburtsdatum = "1990-05-12" });
        var angelegtAntwort = await client.SendAsync(anlegen);
        Assert.That(angelegtAntwort.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var angelegt = await angelegtAntwort.Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var get = Anfrage(HttpMethod.Get, $"/mitglieder/{id}", adminToken);
        var geladen = await (await client.SendAsync(get)).Content.ReadFromJsonAsync<JsonElement>();
        var geburtsdatum = DateTime.Parse(geladen.GetProperty("geburtsdatum").GetString()!);
        Assert.That(geburtsdatum.Date, Is.EqualTo(new DateTime(1990, 5, 12)));
    }

    // Das ist genau der Fund aus Stapel 1 (vier Felder verwarfen ein gewolltes Loeschen
    // bei 200 OK statt es auszufuehren) - hier fuer Mitglied explizit ueber HTTP geprueft,
    // nicht nur auf Service-Ebene.
    [Test]
    public async Task Patch_loescht_email_ueber_HTTP_wirklich()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/mitglieder", adminToken,
            new { vorname = "Patch", nachname = "Mitglied", mitgliedsstatusId, email = "patch@example.org" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/mitglieder/{id}", adminToken, new { email = (string?)null });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("email").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public async Task Patch_mit_vorname_null_liefert_400()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "X", nachname = "Y", mitgliedsstatusId });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/mitglieder/{id}", adminToken, new { vorname = (string?)null });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    // Dieselbe Wache gilt fuer mitgliedsstatusId, istAusbilder und nimmtAnSpielterminenTeil
    // (mitglieder.service.ts wirft fuer alle fuenf Felder dieselbe BadRequestException).
    [Test]
    public async Task Patch_mit_mitgliedsstatusId_null_liefert_400()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "Status", nachname = "Null", mitgliedsstatusId });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/mitglieder/{id}", adminToken, new { mitgliedsstatusId = (int?)null });
        Assert.That((await client.SendAsync(patch)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    /// Bis zum 2026-09-15 stand hier `istAusbilder`; das Kennzeichen ist im Amt "Ausbilder"
    /// aufgegangen. Die Zusicherung bleibt dieselbe: Wer eine Pflichtangabe ausdruecklich
    /// auf null setzt, bekommt eine 400 - null ist etwas anderes als "weglassen".
    [Test]
    public async Task Patch_mit_amtIds_null_liefert_400()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "Ausbilder", nachname = "Null", mitgliedsstatusId });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/mitglieder/{id}", adminToken, new { amtIds = (List<int>?)null });
        Assert.That((await client.SendAsync(patch)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    /// Eine doppelte Id im Rumpf ist ein Bedienfehler, kein Sonderfall - `[ArrayEindeutig]`
    /// faengt sie ab, bevor die Unique-Bedingung der Zuordnungstabelle es als 500 taete.
    [Test]
    public async Task Patch_mit_doppelter_Amt_Id_liefert_400()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "Doppelt", nachname = "Amt", mitgliedsstatusId });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/mitglieder/{id}", adminToken, new { amtIds = new[] { 1, 1 } });
        Assert.That((await client.SendAsync(patch)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Patch_mit_nimmtAnSpielterminenTeil_null_liefert_400()
    {
        using var anlegen = Anfrage(HttpMethod.Post, "/mitglieder", adminToken, new { vorname = "Spielt", nachname = "Null", mitgliedsstatusId });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/mitglieder/{id}", adminToken, new { nimmtAnSpielterminenTeil = (bool?)null });
        Assert.That((await client.SendAsync(patch)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Patch_unbekanntes_Mitglied_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Patch, "/mitglieder/9999", adminToken, new { vorname = "X" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
