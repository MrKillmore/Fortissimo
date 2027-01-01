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

namespace Fortissimo.Api.Tests.Auth;

public class AuthControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;

    [OneTimeSetUp] public async Task Setup() { fabrik = await ApiFabrik.Neu("auth"); client = fabrik.CreateClient(); }
    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private Task<HttpResponseMessage> Login(string email, string password) =>
        client.PostAsJsonAsync("/auth/login", new { email, password });

    /// Direkter DB-Zugriff auf dieselbe Datenbank, gegen die `fabrik` laeuft - fuer
    /// Zustaende, die kein Endpunkt in Task 8 herstellen kann (Konto deaktivieren, ein
    /// zweites Konto mit anderer Rolle anlegen). Das ist genau der DbContext-Scope des
    /// Testhosts, nicht ein separat verbundener.
    private async Task<T> MitDb<T>(Func<FortissimoDbContext, Task<T>> aktion)
    {
        using var scope = fabrik.Services.CreateScope();
        return await aktion(scope.ServiceProvider.GetRequiredService<FortissimoDbContext>());
    }

    /// Die Anmeldung landet im Ereignisprotokoll - gegluecktes wie gescheitertes.
    ///
    /// Die drei Eintraege des Anmeldemoduls standen bis v3.1.37 im Controller, die beiden
    /// des Passwort-Ruecksetzens im Dienst; wer wissen wollte, was Auth protokolliert,
    /// musste zwei Dateien lesen (Befund B6). Beim Verschieben in den Dienst fiel auf, dass
    /// **kein einziger Test** diese Eintraege abdeckte - dieser holt das nach, sonst waere
    /// der Umzug unbelegt geblieben.
    ///
    /// Die gescheiterte Anmeldung traegt die versuchte Adresse, auch wenn es sie nicht
    /// gibt: Genau das zeigt, ob jemand Konten durchprobiert.
    [Test]
    public async Task Die_Anmeldung_landet_im_Protokoll_gegluecket_wie_gescheitert()
    {
        using var falsch = await Login("niemand@example.org", "FalschesPasswort1!");
        Assert.That(falsch.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));

        using var richtig = await Login("admin@test.local", "change-me-please");
        Assert.That(richtig.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var eintraege = await MitDb(db => db.Protokolleintraege.AsNoTracking()
            .Where(e => e.Bereich == ProtokollBereich.ANMELDUNG)
            .OrderBy(e => e.Id).Select(e => e.Text).ToListAsync());

        Assert.Multiple(() =>
        {
            Assert.That(eintraege, Has.Some.Contains("Anmeldung fehlgeschlagen: niemand@example.org"));
            Assert.That(eintraege, Has.Some.Contains("Anmeldung: admin@test.local"));
        });
    }

    private Task SetzeAktiv(string email, bool aktiv) => MitDb(async db =>
    {
        var user = await db.Users.SingleAsync(u => u.Email == email);
        user.Aktiv = aktiv;
        await db.SaveChangesAsync();
        return 0;
    });

    /// Wartet bis zu `frist` auf mindestens `anzahl` Eintraege in `fabrik.Mail.ResetLinks`,
    /// statt eine feste Zeit zu schlafen: der Versand ist bewusst fire-and-forget, eine
    /// feste Wartezeit waere auf einer ausgelasteten Maschine gelegentlich zu kurz.
    private async Task WartetAufResetLink(int anzahl, TimeSpan frist)
    {
        var deadline = DateTime.UtcNow + frist;
        while (fabrik.Mail.ResetLinks.Count < anzahl)
        {
            if (DateTime.UtcNow > deadline) Assert.Fail($"Es wurden nicht innerhalb von {frist} mindestens {anzahl} Reset-Mail(s) verschickt.");
            await Task.Delay(25);
        }
    }

    [Test]
    public async Task Login_des_geseedeten_Admins_liefert_Tokenpaar()
    {
        var r = await Login("admin@test.local", "change-me-please");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var t = await r.Content.ReadFromJsonAsync<TokenPaar>();
        Assert.That(t!.AccessToken.Split('.'), Has.Length.EqualTo(3));
        Assert.That(t.RefreshToken.Split('.'), Has.Length.EqualTo(3));
    }

    [Test]
    public async Task Falsches_Passwort_liefert_401_im_Nest_Format()
    {
        var r = await Login("admin@test.local", "falschfalsch");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("statusCode").GetInt32(), Is.EqualTo(401));
        Assert.That(j.GetProperty("message").GetString(), Is.EqualTo("Ungültige Anmeldedaten"));
        Assert.That(j.GetProperty("error").GetString(), Is.EqualTo("Unauthorized"));
    }

    [Test]
    public async Task Validierungsfehler_liefert_400_mit_deutschen_Meldungen_als_Array()
    {
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "keine-adresse", password = "kurz" });
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("message").ValueKind, Is.EqualTo(JsonValueKind.Array));
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Has.Length.EqualTo(2));
        // Keine ASP.NET-Standardtexte ("The Email field is not a valid e-mail address.") -
        // das Frontend fuegt das Array mit " · " zusammen und zeigt es unveraendert an.
        Assert.That(meldungen, Does.Contain("E-Mail-Adresse ist ungültig"));
        Assert.That(meldungen, Does.Contain("Passwort muss mindestens 8 Zeichen lang sein"));
    }

    [Test]
    public async Task Unbekanntes_Feld_liefert_400()
    {
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please", extra = 1 });
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Refresh_mit_Token_im_Body_liefert_neues_Access_Token()
    {
        var t = await (await Login("admin@test.local", "change-me-please")).Content.ReadFromJsonAsync<TokenPaar>();
        var r = await client.PostAsJsonAsync("/auth/refresh", new { refreshToken = t!.RefreshToken });
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var a = await r.Content.ReadFromJsonAsync<AccessTokenAntwort>();
        Assert.That(a!.AccessToken, Is.Not.Empty);

        var kaputt = await client.PostAsJsonAsync("/auth/refresh", new { refreshToken = t.AccessToken });
        Assert.That(kaputt.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Geschuetzter_Endpunkt_ohne_Token_liefert_401_mit_Token_204()
    {
        var ohne = await client.PostAsJsonAsync("/auth/passwort-aendern", new { aktuellesPasswort = "x", neuesPasswort = "y" });
        Assert.That(ohne.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));

        var t = await (await Login("admin@test.local", "change-me-please")).Content.ReadFromJsonAsync<TokenPaar>();
        using var req = new HttpRequestMessage(HttpMethod.Post, "/auth/passwort-aendern") { Content = JsonContent.Create(new { aktuellesPasswort = "change-me-please", neuesPasswort = "neues-passwort-123" }) };
        req.Headers.Authorization = new("Bearer", t!.AccessToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        // Nach dem Wechsel ist die tokenVersion erhoeht: das alte Refresh-Token ist ungueltig.
        var alt = await client.PostAsJsonAsync("/auth/refresh", new { refreshToken = t.RefreshToken });
        Assert.That(alt.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await Login("admin@test.local", "neues-passwort-123")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        // zurueck fuer die anderen Tests
        var t2 = await (await Login("admin@test.local", "neues-passwort-123")).Content.ReadFromJsonAsync<TokenPaar>();
        using var zurueck = new HttpRequestMessage(HttpMethod.Post, "/auth/passwort-aendern") { Content = JsonContent.Create(new { aktuellesPasswort = "neues-passwort-123", neuesPasswort = "change-me-please" }) };
        zurueck.Headers.Authorization = new("Bearer", t2!.AccessToken);
        await client.SendAsync(zurueck);
    }

    [Test]
    public async Task Passwort_vergessen_antwortet_neutral_und_verschickt_Link_nur_fuer_bekannte_Konten()
    {
        fabrik.Mail.ResetLinks.Clear();
        var r = await client.PostAsJsonAsync("/auth/passwort-vergessen", new { email = "niemand@test.local" });
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("meldung").GetString(), Does.StartWith("Falls ein Konto"));
        Assert.That(fabrik.Mail.ResetLinks, Is.Empty);

        await client.PostAsJsonAsync("/auth/passwort-vergessen", new { email = "admin@test.local" });
        await WartetAufResetLink(1, TimeSpan.FromSeconds(2)); // Versand ist bewusst fire-and-forget
        Assert.That(fabrik.Mail.ResetLinks, Has.Count.EqualTo(1));
        var token = new Uri(fabrik.Mail.ResetLinks[0].Link).Query.Split("token=")[1];

        var reset = await client.PostAsJsonAsync("/auth/passwort-zuruecksetzen", new { token, neuesPasswort = "per-link-gesetzt-123" });
        Assert.That(reset.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        var nochmal = await client.PostAsJsonAsync("/auth/passwort-zuruecksetzen", new { token, neuesPasswort = "per-link-gesetzt-456" });
        Assert.That(nochmal.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "Link ist einmalig");
        // zurueck
        var t = await (await Login("admin@test.local", "per-link-gesetzt-123")).Content.ReadFromJsonAsync<TokenPaar>();
        using var zurueck = new HttpRequestMessage(HttpMethod.Post, "/auth/passwort-aendern") { Content = JsonContent.Create(new { aktuellesPasswort = "per-link-gesetzt-123", neuesPasswort = "change-me-please" }) };
        zurueck.Headers.Authorization = new("Bearer", t!.AccessToken);
        await client.SendAsync(zurueck);
    }

    [Test]
    public async Task Rate_Limit_greift_nach_zehn_Anmeldeversuchen()
    {
        using var eigene = (await ApiFabrik.Neu("ratelimit", rateLimitFaktor: 1)).CreateClient();
        HttpResponseMessage? letzte = null;
        for (var i = 0; i < 11; i++) letzte = await eigene.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "falschfalsch" });
        Assert.That(letzte!.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That((await letzte.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString(), Does.StartWith("Zu viele Versuche"));
    }

    [Test]
    public async Task Deaktiviertes_Konto_kann_nicht_mehr_refreshen()
    {
        var t = await (await Login("admin@test.local", "change-me-please")).Content.ReadFromJsonAsync<TokenPaar>();
        await SetzeAktiv("admin@test.local", false);
        try
        {
            var r = await client.PostAsJsonAsync("/auth/refresh", new { refreshToken = t!.RefreshToken });
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            var j = await r.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(j.GetProperty("message").GetString(), Is.EqualTo("Konto ist deaktiviert"));
            // Waehrend das Konto deaktiviert ist, schlaegt auch die Anmeldung fehl.
            Assert.That((await Login("admin@test.local", "change-me-please")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
        finally
        {
            await SetzeAktiv("admin@test.local", true); // zurueck fuer die anderen Tests
        }
        Assert.That((await Login("admin@test.local", "change-me-please")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Rollenpruefung_laesst_Administrator_durch_und_verweigert_Mitglied()
    {
        // Pinnt die Kette TokenDienst.Pruefregeln (RoleClaimType = "role") -> ClaimsIdentity
        // -> [Authorize(Roles = ...)], auf der Task 9/10 aufbauen - ohne eigenen RolesGuard
        // (siehe Task-8-Bericht). Ein entferntes RoleClaimType waere sonst erst an echten
        // Admin-Endpunkten spaeterer Tasks aufgefallen.
        const string email = "mitglied-rollentest@test.local";
        const string passwort = "irgendein-passwort-12";
        await MitDb(async db =>
        {
            if (!await db.Users.AnyAsync(u => u.Email == email))
                db.Users.Add(new User { Email = email, PasswordHash = BCrypt.Net.BCrypt.HashPassword(passwort, 10), Role = Role.MITGLIED });
            await db.SaveChangesAsync();
            return 0;
        });

        var mitgliedToken = await (await Login(email, passwort)).Content.ReadFromJsonAsync<TokenPaar>();
        using var mReq = new HttpRequestMessage(HttpMethod.Get, "/test/rollen-vertrag");
        mReq.Headers.Authorization = new("Bearer", mitgliedToken!.AccessToken);
        var mAntwort = await client.SendAsync(mReq);
        Assert.That(mAntwort.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        var mJson = await mAntwort.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(mJson.GetProperty("statusCode").GetInt32(), Is.EqualTo(403));
        Assert.That(mJson.GetProperty("message").GetString(), Is.EqualTo("Forbidden resource"));
        Assert.That(mJson.GetProperty("error").GetString(), Is.EqualTo("Forbidden"));

        var adminToken = await (await Login("admin@test.local", "change-me-please")).Content.ReadFromJsonAsync<TokenPaar>();
        using var aReq = new HttpRequestMessage(HttpMethod.Get, "/test/rollen-vertrag");
        aReq.Headers.Authorization = new("Bearer", adminToken!.AccessToken);
        var aAntwort = await client.SendAsync(aReq);
        Assert.That(aAntwort.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }
}
