using System.Net;
using System.Net.Http.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Api.Zeitplan;
using Fortissimo.Shared.Auth;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Zeitplaene;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Api.Tests.Zeitplan;

/// <summary>
/// Prüft die Endpunkte der Jobliste durch den ganzen Stack: Rechte, Statuscodes und Wire-Vertrag.
/// </summary>
public class ZeitplanControllerTests
{
    private ApiFabrik fabrik = null!;
    private WebApplicationFactory<Program> mitLauf = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private string verwaltungToken = null!;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("zeitplan-controller");
        // Die Testfabrik entfernt alle Läufe (siehe Fakes.Einhaengen); dieser Test registriert seinen eigenen.
        mitLauf = fabrik.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddZeitplanAufgabe<TestAufgabe>()));
        client = mitLauf.CreateClient();
        var login = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await login.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        using var anlegen = Anfrage(HttpMethod.Post, "/users", adminToken,
            new { email = "verwaltung@test.local", passwort = "sicher-genug-123", role = "VERWALTUNG" });
        await client.SendAsync(anlegen);
        var vLogin = await client.PostAsJsonAsync("/auth/login", new { email = "verwaltung@test.local", password = "sicher-genug-123" });
        verwaltungToken = (await vLogin.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;
    }

    [OneTimeTearDown]
    public void Teardown()
    {
        client.Dispose();
        mitLauf.Dispose();
        fabrik.Dispose();
    }

    [SetUp]
    public void ProTest() => TestAufgabe.Zuruecksetzen();

    private static HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string? token = null, object? rumpf = null)
    {
        var req = new HttpRequestMessage(methode, pfad);
        if (rumpf is not null) req.Content = JsonContent.Create(rumpf, options: JsonVertrag.Optionen);
        if (token is not null) req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    /// <summary>Ohne Anmeldung gibt es nichts.</summary>
    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/zeitplan");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>Die Verwaltungsrolle darf die Jobliste nicht sehen: Ein Lauf kann Post an alle verschicken.</summary>
    [Test]
    public async Task Verwaltung_liefert_403()
    {
        using var req = Anfrage(HttpMethod.Get, "/zeitplan", verwaltungToken);
        Assert.That((await client.SendAsync(req)).StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        using var put = Anfrage(HttpMethod.Put, "/zeitplan/test-lauf", verwaltungToken,
            new UpdateZeitplanDto(true, Takt.Taeglich(new TimeOnly(7, 0))));
        Assert.That((await client.SendAsync(put)).StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        using var post = Anfrage(HttpMethod.Post, "/zeitplan/test-lauf/ausfuehren", verwaltungToken);
        Assert.That((await client.SendAsync(post)).StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    /// <summary>Der Administrator bekommt die Liste, ändert einen Lauf und führt ihn aus.</summary>
    [Test]
    public async Task Administrator_liest_aendert_und_fuehrt_aus()
    {
        using var liste = Anfrage(HttpMethod.Get, "/zeitplan", adminToken);
        var antwort = await client.SendAsync(liste);
        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var eintraege = (await antwort.Content.ReadFromJsonAsync<List<ZeitplanAufgabeDto>>(JsonVertrag.Optionen))!;
        Assert.That(eintraege.Select(e => e.Schluessel), Does.Contain("test-lauf"));

        using var put = Anfrage(HttpMethod.Put, "/zeitplan/test-lauf", adminToken,
            new UpdateZeitplanDto(false, Takt.AlleStunden(6)));
        var geaendert = await client.SendAsync(put);
        Assert.That(geaendert.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var dto = (await geaendert.Content.ReadFromJsonAsync<ZeitplanAufgabeDto>(JsonVertrag.Optionen))!;
        Assert.That(dto.Aktiv, Is.False);
        Assert.That(dto.Satz, Is.EqualTo("Alle 6 Stunden (0:00, 6:00, 12:00, 18:00 Uhr)"));

        using var post = Anfrage(HttpMethod.Post, "/zeitplan/test-lauf/ausfuehren", adminToken);
        var lauf = await client.SendAsync(post);
        Assert.That(lauf.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await lauf.Content.ReadFromJsonAsync<LaufErgebnisDto>(JsonVertrag.Optionen))!.Erfolg, Is.True);
    }

    /// <summary>Ungültiges ergibt 400, ein unbekannter Lauf 404, ein fehlender Rumpf 400.</summary>
    [Test]
    public async Task Fehlerfaelle_liefern_die_richtigen_Statuscodes()
    {
        using var ungueltig = Anfrage(HttpMethod.Put, "/zeitplan/test-lauf", adminToken,
            new UpdateZeitplanDto(true, Takt.Monatlich(31, new TimeOnly(7, 0))));
        Assert.That((await client.SendAsync(ungueltig)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));

        using var unbekannt = Anfrage(HttpMethod.Put, "/zeitplan/gibt-es-nicht", adminToken,
            new UpdateZeitplanDto(true, Takt.Taeglich(new TimeOnly(7, 0))));
        Assert.That((await client.SendAsync(unbekannt)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        using var ohneRumpf = new HttpRequestMessage(HttpMethod.Put, "/zeitplan/test-lauf")
        { Content = new StringContent("null", System.Text.Encoding.UTF8, "application/json") };
        ohneRumpf.Headers.Authorization = new("Bearer", adminToken);
        Assert.That((await client.SendAsync(ohneRumpf)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    /// <summary>Optionen lassen sich über den Endpunkt ändern; Ungültiges ergibt 400.</summary>
    [Test]
    public async Task Optionen_aendern_liefert_200_und_Ungueltiges_400()
    {
        using var gut = Anfrage(HttpMethod.Put, "/zeitplan/test-lauf", adminToken,
            new UpdateZeitplanDto(true, Takt.Taeglich(new TimeOnly(7, 0)), [new("zahl", 8)]));
        var antwort = await client.SendAsync(gut);
        Assert.That(antwort.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var dto = (await antwort.Content.ReadFromJsonAsync<ZeitplanAufgabeDto>(JsonVertrag.Optionen))!;
        Assert.That(dto.Optionen.Single(o => o.Option.Schluessel == "zahl").Wert, Is.EqualTo(8));

        using var schlecht = Anfrage(HttpMethod.Put, "/zeitplan/test-lauf", adminToken,
            new UpdateZeitplanDto(true, Takt.Taeglich(new TimeOnly(7, 0)), [new("zahl", 99)]));
        Assert.That((await client.SendAsync(schlecht)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));

        using var zurueck = Anfrage(HttpMethod.Put, "/zeitplan/test-lauf", adminToken,
            new UpdateZeitplanDto(true, Takt.Taeglich(new TimeOnly(7, 0)), [new("zahl", 5)]));
        await client.SendAsync(zurueck);
    }
}
