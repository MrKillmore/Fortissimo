using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Shared.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Api.Tests.Users;

public class UsersControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;

    [OneTimeSetUp] public async Task Setup() { fabrik = await ApiFabrik.Neu("users-controller"); client = fabrik.CreateClient(); }
    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private async Task<string> AdminToken()
    {
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        var t = await r.Content.ReadFromJsonAsync<TokenPaar>();
        return t!.AccessToken;
    }

    private HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string token, object? rumpf = null)
    {
        var req = new HttpRequestMessage(methode, pfad);
        if (rumpf is not null) req.Content = JsonContent.Create(rumpf);
        req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    [Test]
    public async Task GetUsers_liefert_Liste_ohne_Passworthash()
    {
        var token = await AdminToken();
        using var req = Anfrage(HttpMethod.Get, "/users", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.ValueKind, Is.EqualTo(JsonValueKind.Array));
        // Gegen das konkrete Admin-Element pruefen statt gegen .Single(): die Fixture teilt
        // eine Datenbank ueber alle Tests dieser Klasse, andere Tests legen dort weitere
        // Benutzer an - dieser Test darf nicht davon abhaengen, vor ihnen zu laufen.
        var admin = j.EnumerateArray().Single(u => u.GetProperty("email").GetString() == "admin@test.local");
        var schluessel = admin.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
        Assert.That(schluessel, Is.EqualTo(new[] { "aktiv", "createdAt", "email", "id", "mitglied", "mussPasswortAendern", "role", "tokenVersion" }));
        Assert.That(admin.TryGetProperty("passwordHash", out _), Is.False);
    }

    [Test]
    public async Task Post_users_liefert_201()
    {
        var token = await AdminToken();
        using var req = Anfrage(HttpMethod.Post, "/users", token, new { email = "neu-201@example.org", passwort = "sicher-genug-123", role = "VERWALTUNG" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("email").GetString(), Is.EqualTo("neu-201@example.org"));
        Assert.That(j.GetProperty("role").GetString(), Is.EqualTo("VERWALTUNG"));
    }

    [Test]
    public async Task Post_users_mit_unbekannter_Rolle_liefert_400_mit_message_Array()
    {
        var token = await AdminToken();
        using var req = Anfrage(HttpMethod.Post, "/users", token, new { email = "hausmeister@example.org", passwort = "sicher-genug-123", role = "HAUSMEISTER" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("message").ValueKind, Is.EqualTo(JsonValueKind.Array));
        // Nicht nur die Form (Array), auch den Inhalt pruefen - das Frontend zeigt genau
        // diesen Text unveraendert an.
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Is.EqualTo(new[] { "role hat einen ungültigen Wert" }));
    }

    [Test]
    public async Task Patch_mit_unbekannter_Rolle_liefert_400_mit_message_Inhalt()
    {
        var token = await AdminToken();
        using var anlegen = Anfrage(HttpMethod.Post, "/users", token, new { email = "patch-unbekannte-rolle@example.org", passwort = "sicher-genug-123", role = "MITGLIED" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/users/{id}", token, new { role = "HAUSMEISTER" });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("message").ValueKind, Is.EqualTo(JsonValueKind.Array));
        // Feldname hier bewusst "$" statt "role" (siehe JsonEinstellungen.Meldung): der
        // Fehler entsteht innerhalb des Feld<T>-Konverters, dessen JsonException keinen
        // Pfad zur Rolle traegt - ausserhalb des Umfangs dieser Aufgabe, aber der reale
        // Text soll gepinnt sein statt nur "irgendein Array".
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Is.EqualTo(new[] { "$ hat einen ungültigen Wert" }));
    }

    [Test]
    public async Task Patch_als_Nicht_Admin_liefert_403_im_Nest_Format()
    {
        var adminToken = await AdminToken();
        using var anlegen = Anfrage(HttpMethod.Post, "/users", adminToken, new { email = "verwaltung-403@example.org", passwort = "sicher-genug-123", role = "VERWALTUNG" });
        await client.SendAsync(anlegen);

        var loginR = await client.PostAsJsonAsync("/auth/login", new { email = "verwaltung-403@example.org", password = "sicher-genug-123" });
        var loginToken = (await loginR.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var req = Anfrage(HttpMethod.Patch, "/users/1", loginToken, new { aktiv = false });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("statusCode").GetInt32(), Is.EqualTo(403));
        Assert.That(j.GetProperty("message").GetString(), Is.EqualTo("Forbidden resource"));
        Assert.That(j.GetProperty("error").GetString(), Is.EqualTo("Forbidden"));
    }

    [Test]
    public async Task Get_unbekannter_Benutzer_liefert_404()
    {
        var token = await AdminToken();
        using var req = Anfrage(HttpMethod.Get, "/users/9999", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("message").GetString(), Is.EqualTo("Benutzer 9999 existiert nicht"));
    }

    [Test]
    public async Task Post_users_mit_vorhandener_Email_liefert_409()
    {
        var token = await AdminToken();
        using var erste = Anfrage(HttpMethod.Post, "/users", token, new { email = "doppelt@example.org", passwort = "sicher-genug-123", role = "MITGLIED" });
        await client.SendAsync(erste);

        using var zweite = Anfrage(HttpMethod.Post, "/users", token, new { email = "doppelt@example.org", passwort = "sicher-genug-123", role = "MITGLIED" });
        var r = await client.SendAsync(zweite);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("message").GetString(), Does.Contain("email"));
    }

    [Test]
    public async Task Patch_aendert_nur_das_gesetzte_Feld()
    {
        var token = await AdminToken();
        using var anlegen = Anfrage(HttpMethod.Post, "/users", token, new { email = "patch-teilweise@example.org", passwort = "sicher-genug-123", role = "VERWALTUNG" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/users/{id}", token, new { aktiv = false });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("aktiv").GetBoolean(), Is.False);
        Assert.That(j.GetProperty("email").GetString(), Is.EqualTo("patch-teilweise@example.org"));
        Assert.That(j.GetProperty("role").GetString(), Is.EqualTo("VERWALTUNG"));
    }

    [Test]
    public async Task Post_passwort_liefert_201()
    {
        var token = await AdminToken();
        using var anlegen = Anfrage(HttpMethod.Post, "/users", token, new { email = "passwort-201@example.org", passwort = "sicher-genug-123", role = "MITGLIED" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var req = Anfrage(HttpMethod.Post, $"/users/{id}/passwort", token, new { passwort = "ein-neues-passwort-1" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("mussPasswortAendern").GetBoolean(), Is.True);
    }

    [Test]
    public async Task Patch_mit_ungueltiger_Email_liefert_400_mit_deutscher_Meldung()
    {
        var token = await AdminToken();
        using var anlegen = Anfrage(HttpMethod.Post, "/users", token, new { email = "feld-email@example.org", passwort = "sicher-genug-123", role = "MITGLIED" });
        var angelegt = await (await client.SendAsync(anlegen)).Content.ReadFromJsonAsync<JsonElement>();
        var id = angelegt.GetProperty("id").GetInt32();

        using var patch = Anfrage(HttpMethod.Patch, $"/users/{id}", token, new { email = "keine-email-adresse" });
        var r = await client.SendAsync(patch);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("message").ValueKind, Is.EqualTo(JsonValueKind.Array));
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Does.Contain("E-Mail-Adresse ist ungültig"));
    }

    [Test]
    public async Task Post_users_ohne_Rumpffelder_liefert_400_mit_deutschen_Meldungen()
    {
        var token = await AdminToken();
        using var req = Anfrage(HttpMethod.Post, "/users", token, new { });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Does.Contain("E-Mail-Adresse ist erforderlich"));
        Assert.That(meldungen, Does.Contain("Passwort ist erforderlich"));
        Assert.That(meldungen, Does.Contain("Rolle ist erforderlich"));
    }

    // Regression: "Role Role" (nicht-nullbares Enum) bekommt bei fehlendem JSON-Schluessel
    // stillschweigend seinen Default-Wert (ADMINISTRATOR = 0), sodass [Required] ins Leere
    // liefe und ein Aufruf ohne "role" unbemerkt ein aktives Administratorkonto anlegen
    // wuerde - deshalb ist CreateUserDto.Role als Role? typisiert.
    [Test]
    public async Task Post_users_ohne_Rolle_legt_keinen_heimlichen_Administrator_an()
    {
        var token = await AdminToken();
        using var req = Anfrage(HttpMethod.Post, "/users", token, new { email = "ohne-rolle@example.org", passwort = "sicher-genug-123" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Does.Contain("Rolle ist erforderlich"));
    }

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/users");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
