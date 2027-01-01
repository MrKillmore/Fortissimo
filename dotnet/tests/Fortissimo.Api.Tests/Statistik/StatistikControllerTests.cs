using System.Net;
using System.Net.Http.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Statistik;

/// HTTP-Ebene von backend/src/statistik/statistik.controller.ts - die Fachlogik jeder
/// einzelnen Auswertung ist bereits ueber StatistikServiceTests und die *Tests der reinen
/// Berechnungsfunktionen abgedeckt; hier geht es nur um Routen und Rollen.
public class StatistikControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("statistik-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private HttpRequestMessage Anfrage(string pfad, string? token)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, pfad);
        if (token is not null) req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    private static readonly string[] Endpunkte =
    [
        "/statistik/mitglieder", "/statistik/ausruestung", "/statistik/notenarchiv", "/statistik/termine",
        "/statistik/zuverlaessigkeit", "/statistik/jahre", "/statistik/probenplanung", "/statistik/mitglied/1", "/statistik/kunde/1",
    ];

    [Test]
    public async Task Ohne_Token_liefern_alle_Endpunkte_401()
    {
        foreach (var pfad in Endpunkte)
        {
            using var req = Anfrage(pfad, null);
            var r = await client.SendAsync(req);
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), pfad);
        }
    }

    [Test]
    public async Task Als_Mitglied_liefern_alle_Endpunkte_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-statistik@example.org", Role.MITGLIED);
        foreach (var pfad in Endpunkte)
        {
            using var req = Anfrage(pfad, mitgliedToken);
            var r = await client.SendAsync(req);
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), pfad);
        }
    }

    [Test]
    public async Task Als_Administrator_liefern_alle_Endpunkte_200()
    {
        foreach (var pfad in Endpunkte)
        {
            using var req = Anfrage(pfad, adminToken);
            var r = await client.SendAsync(req);
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK), pfad);
        }
    }

    [Test]
    public async Task Als_Verwaltung_liefern_alle_Endpunkte_200()
    {
        var verwaltungToken = await Rollen.Token(client, adminToken, "verwaltung-statistik@example.org", Role.VERWALTUNG);
        foreach (var pfad in Endpunkte)
        {
            using var req = Anfrage(pfad, verwaltungToken);
            var r = await client.SendAsync(req);
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK), pfad);
        }
    }
}
