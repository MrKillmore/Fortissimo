using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Version;

/// Zwei Endpunkte mit zwei verschiedenen Zugangsregeln.
///
/// **Warum getrennt:** Die Seite "Was ist neu" verlangt eine Anmeldung, der Verlauf hing
/// aber bis zum 2026-09-18 an `GET /version` - dem einzigen Endpunkt ohne Anmeldung, weil
/// die Anmeldeseite Vereinsname und Nummer braucht. Damit war der gesamte Verlauf fuer
/// jeden im Netz abrufbar; der Schutz sass allein in der Oberflaeche.
///
/// Die Nummer bleibt offen: Ohne sie zeigt die Anmeldeseite keine Version, und sie verraet
/// nichts, was ein Aufruf der Startseite nicht ohnehin zeigt.
public class VersionEndpunktTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string token = null!;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("version-endpunkt");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        token = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    [Test]
    public async Task Der_Verlauf_ist_ohne_Anmeldung_nicht_zu_haben()
    {
        var r = await client.GetAsync("/version/changelog");

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Mit_Anmeldung_kommt_der_Verlauf()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "/version/changelog");
        req.Headers.Authorization = new("Bearer", token);

        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var abschnitte = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(abschnitte.ValueKind, Is.EqualTo(JsonValueKind.Array));
        Assert.That(abschnitte.GetArrayLength(), Is.GreaterThan(0),
            "die echte CHANGELOG.md des Projekts wird mitgelesen - eine leere Antwort hiesse, dass sie nicht gefunden wird");
    }

    /// Die Nummer bleibt offen - **und der Verlauf darf dort nicht mehr mitkommen.**
    /// Genau das war der Befund: Ein Feld `changelog` in dieser Antwort macht jede
    /// Absicherung am zweiten Endpunkt wertlos.
    [Test]
    public async Task Die_Nummer_kommt_ohne_Anmeldung_aber_ohne_Verlauf()
    {
        var r = await client.GetAsync("/version");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var info = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Multiple(() =>
        {
            Assert.That(info.TryGetProperty("version", out _), Is.True, "die Anmeldeseite zeigt die Nummer");
            Assert.That(info.TryGetProperty("vereinsname", out _), Is.True, "die Anmeldeseite zeigt den Vereinsnamen");
            Assert.That(info.TryGetProperty("changelog", out _), Is.False,
                "der Verlauf gehoert hinter die Anmeldung - siehe /version/changelog");
        });
    }

    /// <summary>Wer „Was ist neu“ noch nie gesehen hat, wird hingewiesen; nach dem Sehen nicht mehr.</summary>
    [Test]
    public async Task Der_Hinweis_kommt_einmal_und_dann_nicht_mehr()
    {
        var vorher = await Hole("/version/neuigkeiten");
        Assert.That(vorher.GetProperty("zeigen").GetBoolean(), Is.True, "noch nie gesehen");

        using var post = new HttpRequestMessage(HttpMethod.Post, "/version/neuigkeiten/gesehen");
        post.Headers.Authorization = new("Bearer", token);
        Assert.That((await client.SendAsync(post)).StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        var nachher = await Hole("/version/neuigkeiten");
        Assert.That(nachher.GetProperty("zeigen").GetBoolean(), Is.False, "gesehen: kein Hinweis mehr");
    }

    /// <summary>Ohne Anmeldung gibt es weder die Frage noch das Merken.</summary>
    [Test]
    public async Task Der_Hinweis_verlangt_eine_Anmeldung()
    {
        Assert.That((await client.GetAsync("/version/neuigkeiten")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await client.PostAsync("/version/neuigkeiten/gesehen", null)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    private async Task<JsonElement> Hole(string pfad)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, pfad);
        req.Headers.Authorization = new("Bearer", token);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        return await r.Content.ReadFromJsonAsync<JsonElement>();
    }
}
