using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Terminarten;

public class TerminartenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("terminarten-controller");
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

    private async Task<int> NeuerInstrumententyp(string wert)
    {
        using var vortragsartenReq = Anfrage(HttpMethod.Get, "/stammdaten/vortragsarten", adminToken);
        var vortragsarten = await (await client.SendAsync(vortragsartenReq)).Content.ReadFromJsonAsync<JsonElement>();
        var marschId = vortragsarten.EnumerateArray().First().GetProperty("id").GetInt32();

        using var req = Anfrage(HttpMethod.Post, "/instrumententypen", adminToken, new { wert, vortragsartIds = new[] { marschId } });
        var j = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        return j.GetProperty("id").GetInt32();
    }

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/terminarten");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Get_als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-terminarten@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/terminarten", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Post_liefert_201_mit_Mindestbesetzung()
    {
        var instrumententypId = await NeuerInstrumententyp("Piccolo-T");
        using var req = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new
        {
            wert = "Hochzeit-T", preisvorschlagCent = 60000,
            mindestbesetzung = new[] { new { instrumententypId, stimme = 1, anzahl = 2 } },
        });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var mindestbesetzung = j.GetProperty("mindestbesetzung").EnumerateArray().ToArray();
        Assert.That(mindestbesetzung, Has.Length.EqualTo(1));
        Assert.That(mindestbesetzung[0].GetProperty("terminartId").GetInt32(), Is.EqualTo(j.GetProperty("id").GetInt32()));
        Assert.That(mindestbesetzung[0].GetProperty("anzahl").GetInt32(), Is.EqualTo(2));
    }

    [Test]
    public async Task Post_ohne_mindestbesetzung_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new { wert = "Hochzeit-T" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Post_mit_Stimme_0_liefert_400()
    {
        var instrumententypId = await NeuerInstrumententyp("Piccolo-T2");
        using var req = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new
        { wert = "Hochzeit-T2", mindestbesetzung = new[] { new { instrumententypId, stimme = 0, anzahl = 1 } } });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    // Trap-Regression (nested-response-roundtrip-validation-bug): die GET-Zeile traegt "id"
    // und "terminartId" - das PATCH-DTO (MindestbesetzungSchreibDto) kennt beide Felder nicht.
    [Test]
    public async Task Patch_mit_der_GET_Form_der_Mindestbesetzung_wird_abgelehnt()
    {
        var instrumententypId = await NeuerInstrumententyp("Piccolo-T3");
        using var anlegen = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new
        { wert = "Hochzeit-T3", mindestbesetzung = new[] { new { instrumententypId, stimme = 1, anzahl = 1 } } });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();
        var mindestbesetzung = angelegt.GetProperty("mindestbesetzung");

        using var patch = Anfrage(HttpMethod.Patch, $"/terminarten/{id}", adminToken, new { mindestbesetzung });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Has.Some.Contains("darf nicht angegeben werden"));
    }

    [Test]
    public async Task Patch_ersetzt_die_Mindestbesetzung_und_liefert_200()
    {
        var instrumententypId = await NeuerInstrumententyp("Piccolo-T4");
        using var anlegen = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new
        { wert = "Hochzeit-T4", mindestbesetzung = new[] { new { instrumententypId, stimme = 1, anzahl = 2 } } });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/terminarten/{id}", adminToken, new
        { mindestbesetzung = new[] { new { instrumententypId, stimme = 1, anzahl = 5 } } });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var mindestbesetzung = j.GetProperty("mindestbesetzung").EnumerateArray().ToArray();
        Assert.That(mindestbesetzung, Has.Length.EqualTo(1));
        Assert.That(mindestbesetzung[0].GetProperty("anzahl").GetInt32(), Is.EqualTo(5));
    }

    /// Die Vortragsart ist das Bindeglied zu den Instrumentenzuordnungen der Mitglieder -
    /// sie muss den Rueckweg ueber GET und PATCH ueberstehen.
    [Test]
    public async Task Post_mit_Vortragsart_liefert_sie_zurueck()
    {
        var vortragsartId = await ErsteVortragsart();
        using var req = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new
        { wert = "Umzug-TV", vortragsartId, mindestbesetzung = Array.Empty<object>() });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("vortragsartId").GetInt32(), Is.EqualTo(vortragsartId));
    }

    /// Ohne Vortragsart bleibt die Terminart anlegbar - das Feld ist ausdruecklich optional,
    /// damit bestehende Terminarten nicht zum Datenproblem werden.
    [Test]
    public async Task Post_ohne_Vortragsart_liefert_null()
    {
        using var req = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new
        { wert = "Umzug-TV0", mindestbesetzung = Array.Empty<object>() });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("vortragsartId").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public async Task Post_mit_unbekannter_Vortragsart_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new
        { wert = "Umzug-TV1", vortragsartId = 999999, mindestbesetzung = Array.Empty<object>() });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    /// Der Fremdschluessel allein zeigt auf JEDEN Stammdatenwert - eine Jackengroesse als
    /// Vortragsart waere fuer die Datenbank in Ordnung. Geprueft wird deshalb die KATEGORIE.
    [Test]
    public async Task Post_mit_Stammdatenwert_der_falschen_Kategorie_liefert_400()
    {
        using var kategorieReq = Anfrage(HttpMethod.Get, "/stammdaten/mitgliedsstatus", adminToken);
        var werte = await (await client.SendAsync(kategorieReq)).Content.ReadFromJsonAsync<JsonElement>();
        var fremdeId = werte.EnumerateArray().First().GetProperty("id").GetInt32();

        using var req = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new
        { wert = "Umzug-TV2", vortragsartId = fremdeId, mindestbesetzung = Array.Empty<object>() });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    /// Setzen UND Loeschen: Ein gesetztes Feld mit dem Wert null nimmt die Vortragsart
    /// ausdruecklich wieder weg - ein weggelassenes Feld dagegen laesst sie stehen.
    [Test]
    public async Task Patch_setzt_und_loescht_die_Vortragsart()
    {
        var vortragsartId = await ErsteVortragsart();
        using var anlegen = Anfrage(HttpMethod.Post, "/terminarten", adminToken, new
        { wert = "Umzug-TV3", mindestbesetzung = Array.Empty<object>() });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var setzen = Anfrage(HttpMethod.Patch, $"/terminarten/{id}", adminToken, new { vortragsartId });
        var gesetzt = await (await client.SendAsync(setzen)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(gesetzt.GetProperty("vortragsartId").GetInt32(), Is.EqualTo(vortragsartId));

        // Ein anderes Feld anfassen, ohne die Vortragsart zu nennen: Sie muss stehen bleiben.
        using var anderes = Anfrage(HttpMethod.Patch, $"/terminarten/{id}", adminToken, new { wert = "Umzug-TV3b" });
        var unveraendert = await (await client.SendAsync(anderes)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(unveraendert.GetProperty("vortragsartId").GetInt32(), Is.EqualTo(vortragsartId));

        using var loeschen = Anfrage(HttpMethod.Patch, $"/terminarten/{id}", adminToken,
            new Dictionary<string, object?> { ["vortragsartId"] = null });
        var geleert = await (await client.SendAsync(loeschen)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(geleert.GetProperty("vortragsartId").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    private async Task<int> ErsteVortragsart()
    {
        using var req = Anfrage(HttpMethod.Get, "/stammdaten/vortragsarten", adminToken);
        var werte = await (await client.SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        return werte.EnumerateArray().First().GetProperty("id").GetInt32();
    }

    [Test]
    public async Task Patch_unbekannte_Terminart_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Patch, "/terminarten/9999", adminToken, new { aktiv = false });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
