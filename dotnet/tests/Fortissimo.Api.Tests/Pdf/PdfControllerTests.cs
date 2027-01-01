using System.Net;
using System.Net.Http.Json;
using System.Text;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Pdf;

/// HTTP-Ebene von backend/src/pdf/pdf.controller.ts.
public class PdfControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("pdf-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string? token, object? rumpf = null)
    {
        var req = new HttpRequestMessage(methode, pfad);
        if (rumpf is not null) req.Content = JsonContent.Create(rumpf);
        if (token is not null) req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    private static readonly object GueltigeListe = new
    {
        titel = "Testliste",
        spalten = new[] { "Name", "Ort" },
        zeilen = new[] { new[] { "Anna", "Bremen" }, new[] { "Bert", "Hamburg" } },
    };

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        using var req = Anfrage(HttpMethod.Post, "/pdf/liste", null, GueltigeListe);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-pdf@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Post, "/pdf/liste", mitgliedToken, GueltigeListe);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Ohne_Rumpf_liefert_400()
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/pdf/liste") { Content = new StringContent("null", Encoding.UTF8, "application/json") };
        req.Headers.Authorization = new("Bearer", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Ohne_Titel_liefert_400()
    {
        using var req = Anfrage(HttpMethod.Post, "/pdf/liste", adminToken, new { spalten = new[] { "A" }, zeilen = Array.Empty<string[]>() });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Liefert_ein_gueltiges_Pdf_mit_dem_Titel_als_Dateiname()
    {
        using var req = Anfrage(HttpMethod.Post, "/pdf/liste", adminToken, GueltigeListe);
        var r = await client.SendAsync(req);

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(r.Content.Headers.ContentType!.MediaType, Is.EqualTo("application/pdf"));
        Assert.That(r.Content.Headers.ContentDisposition!.DispositionType, Is.EqualTo("inline"));
        Assert.That(Uri.UnescapeDataString(r.Content.Headers.ContentDisposition!.FileName!.Trim('"')), Is.EqualTo("Testliste.pdf"));

        var bytes = await r.Content.ReadAsByteArrayAsync();
        Assert.That(bytes.Length, Is.GreaterThan(200));
        Assert.That(Encoding.ASCII.GetString(bytes, 0, 4), Is.EqualTo("%PDF"));
    }

    [Test]
    public async Task Leere_Zeilen_sind_erlaubt()
    {
        using var req = Anfrage(HttpMethod.Post, "/pdf/liste", adminToken, new { titel = "Leer", spalten = new[] { "A" }, zeilen = Array.Empty<string[]>() });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }
}
