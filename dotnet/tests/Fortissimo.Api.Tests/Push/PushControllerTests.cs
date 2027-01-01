using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Push;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Shared.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace Fortissimo.Api.Tests.Push;

/// Prueft den Push-Controller gegen den echten `PushDienst` (nicht `PushFake`) - der Seam
/// aus Task 7 (`ApiFabrik.Neu(..., pushEcht: true)`): `IPush` bleibt `PushDienst`, nur der
/// `HttpClient` des Typed Clients wird auf einen Fake-Handler umgebogen und echte
/// VAPID-Test-Schluessel gesetzt (siehe task-7-report.md, Abschnitt "Seam fuer Task 10").
public class PushControllerTests
{
    private WebApplicationFactory<Program> fabrik = null!;
    private HttpClient client = null!;
    private static readonly (string Oeffentlich, string Privat) Vapid = VapidTestSchluessel.ErzeugeSchluesselpaar();

    [OneTimeSetUp]
    public async Task Setup()
    {
        var basis = await ApiFabrik.Neu("push-controller", pushEcht: true);
        fabrik = basis.WithWebHostBuilder(b =>
        {
            b.UseSetting("VAPID_PUBLIC_KEY", Vapid.Oeffentlich);
            b.UseSetting("VAPID_PRIVATE_KEY", Vapid.Privat);
            // Der Typed Client (`AddHttpClient<IPush, PushDienst>()` in Program.cs) laesst
            // sich von aussen nicht per ConfigurePrimaryHttpMessageHandler umbauen - das
            // ginge nur an derselben AddHttpClient-Kette. PostConfigure auf die schon
            // registrierten HttpClientFactoryOptions ist der Seam dafuer (siehe Task-7-Bericht).
            b.ConfigureServices(s => s.PostConfigure<HttpClientFactoryOptions>(nameof(PushDienst), o =>
                o.HttpMessageHandlerBuilderActions.Add(hb => hb.PrimaryHandler = new AntwortHandler(HttpStatusCode.Created))));
        });
        client = fabrik.CreateClient();
    }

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

    private async Task<T> MitDb<T>(Func<FortissimoDbContext, Task<T>> aktion)
    {
        using var scope = fabrik.Services.CreateScope();
        return await aktion(scope.ServiceProvider.GetRequiredService<FortissimoDbContext>());
    }

    [Test]
    public async Task Schluessel_liefert_den_echten_oeffentlichen_Schluessel_und_aktiv_true()
    {
        var token = await AdminToken();
        using var req = Anfrage(HttpMethod.Get, "/push/schluessel", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("schluessel").GetString(), Is.EqualTo(Vapid.Oeffentlich));
        Assert.That(j.GetProperty("aktiv").GetBoolean(), Is.True);
    }

    [Test]
    public async Task Schluessel_ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/push/schluessel");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Abo_anlegen_liefert_204_und_legt_eine_Zeile_in_PushAbo_an()
    {
        var token = await AdminToken();
        const string endpoint = "https://push.example/controller-test-1";
        using var req = Anfrage(HttpMethod.Post, "/push/abo", token, new { endpoint, p256dh = "p1", auth = "a1" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(await r.Content.ReadAsStringAsync(), Is.Empty);
        Assert.That(await MitDb(db => db.PushAbos.AnyAsync(a => a.Endpoint == endpoint)), Is.True);
    }

    [Test]
    public async Task Abo_mit_fehlendem_auth_liefert_400_mit_deutscher_Meldung()
    {
        var token = await AdminToken();
        using var req = Anfrage(HttpMethod.Post, "/push/abo", token, new { endpoint = "https://push.example/controller-ungueltig", p256dh = "p1" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("message").ValueKind, Is.EqualTo(JsonValueKind.Array));
        var meldungen = j.GetProperty("message").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.That(meldungen, Does.Contain("Auth ist erforderlich"));
    }

    [Test]
    public async Task Abo_kuendigen_liefert_204_und_entfernt_die_Zeile()
    {
        var token = await AdminToken();
        const string endpoint = "https://push.example/controller-test-2";
        using var anlegen = Anfrage(HttpMethod.Post, "/push/abo", token, new { endpoint, p256dh = "p2", auth = "a2" });
        await client.SendAsync(anlegen);
        Assert.That(await MitDb(db => db.PushAbos.AnyAsync(a => a.Endpoint == endpoint)), Is.True, "Vorbedingung");

        using var kuendigen = Anfrage(HttpMethod.Post, "/push/abo/kuendigen", token, new { endpoint });
        var r = await client.SendAsync(kuendigen);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(await MitDb(db => db.PushAbos.AnyAsync(a => a.Endpoint == endpoint)), Is.False);
    }
}
