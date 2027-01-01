using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;

namespace Fortissimo.Api.Tests.Optionen;

/// <summary>Provides tests for the options endpoints and the protection of the club files.</summary>
public class OptionenControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string admin = null!;
    private string verwaltung = null!;

    /// <summary>Starts the application and signs in both roles.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("optionen-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        admin = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;
        verwaltung = await Rollen.Token(client, admin, "verwaltung-optionen@example.org", Role.VERWALTUNG);
    }

    /// <summary>Stops the application.</summary>
    [OneTimeTearDown]
    public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private async Task<HttpResponseMessage> Sende(HttpMethod methode, string pfad, string token, object? rumpf = null, HttpContent? inhalt = null)
    {
        using var req = new HttpRequestMessage(methode, pfad);
        req.Content = inhalt ?? (rumpf is null ? null : JsonContent.Create(rumpf));
        req.Headers.Authorization = new("Bearer", token);
        return await client.SendAsync(req);
    }

    private static async Task<int[]> Jahre(HttpResponseMessage r) =>
        [.. (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("jubilaeumsjahre").EnumerateArray().Select(e => e.GetInt32())];

    /// <summary>Verifies that the management role reads the default anniversary years.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test, Order(1)]
    public async Task Die_Verwaltung_liest_die_Vorgabejahre()
    {
        var r = await Sende(HttpMethod.Get, "/optionen", verwaltung);

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await Jahre(r), Is.EqualTo(new[] { 5, 10, 25, 50 }));
    }

    /// <summary>Verifies that the management role cannot change options.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Die_Verwaltung_aendert_keine_Optionen()
    {
        var r = await Sende(HttpMethod.Patch, "/optionen", verwaltung, new { jubilaeumsjahre = new[] { 1 } });

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    /// <summary>Verifies that saved years come back sorted and that an empty list is allowed.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test, Order(2)]
    public async Task Der_Administrator_speichert_sortiert_und_auch_leer()
    {
        var gesetzt = await Sende(HttpMethod.Patch, "/optionen", admin, new { jubilaeumsjahre = new[] { 40, 1, 100 } });
        Assert.That(await Jahre(gesetzt), Is.EqualTo(new[] { 1, 40, 100 }));

        await Sende(HttpMethod.Patch, "/optionen", admin, new { jubilaeumsjahre = Array.Empty<int>() });
        Assert.That(await Jahre(await Sende(HttpMethod.Get, "/optionen", admin)), Is.Empty);
    }

    /// <summary>Verifies that invalid years are rejected.</summary>
    /// <param name="jahre">The rejected years.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [TestCase(new[] { 0 })]
    [TestCase(new[] { 101 })]
    [TestCase(new[] { 5, 5 })]
    [TestCase(new[] { 1, 2, 3, 4, 5, 6 })]
    public async Task Ungueltige_Jahre_ergeben_400(int[] jahre)
    {
        var r = await Sende(HttpMethod.Patch, "/optionen", admin, new { jubilaeumsjahre = jahre });

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    /// <summary>Verifies that a body without years is rejected instead of clearing them.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Ein_Rumpf_ohne_Jahre_ergibt_400()
    {
        var r = await Sende(HttpMethod.Patch, "/optionen", admin, new { });

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    private async Task<HttpResponseMessage> Hochladen(string token, string? entityType)
    {
        var liste = await (await Sende(HttpMethod.Get, "/stammdaten/dateikategorien", admin)).Content.ReadFromJsonAsync<JsonElement>();
        var formular = new MultipartFormDataContent
        {
            { new ByteArrayContent([1, 2, 3]), "datei", "satzung.txt" },
            { new StringContent(liste[0].GetProperty("id").GetInt32().ToString()), "kategorieId" },
        };
        if (entityType is not null)
        {
            formular.Add(new StringContent(entityType), "entityType");
            formular.Add(new StringContent("1"), "entityId");
        }
        return await Sende(HttpMethod.Post, "/dateianhaenge", token, inhalt: formular);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    /// <summary>Verifies that only the administrator changes files of the club data.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Dateien_der_Vereinsdaten_aendert_nur_der_Administrator()
    {
        var verboten = await Hochladen(verwaltung, "Vereinsdaten");
        var satzung = await Json(await Hochladen(admin, "Vereinsdaten"));
        var id = satzung.GetProperty("id").GetInt32();
        var verknuepfung = satzung.GetProperty("verknuepfungen")[0].GetProperty("id").GetInt32();
        var frei = (await Json(await Hochladen(verwaltung, null))).GetProperty("id").GetInt32();
        var kategorie = satzung.GetProperty("kategorieId").GetInt32();

        HttpStatusCode[] antworten =
        [
            verboten.StatusCode,
            (await Sende(HttpMethod.Patch, $"/dateianhaenge/{id}", verwaltung, new { dateiname = "x.txt" })).StatusCode,
            (await Sende(HttpMethod.Delete, $"/dateianhaenge/{id}", verwaltung)).StatusCode,
            (await Sende(HttpMethod.Delete, $"/dateianhaenge/{id}/verknuepfungen/{verknuepfung}", verwaltung)).StatusCode,
            (await Sende(HttpMethod.Post, $"/dateianhaenge/{frei}/verknuepfungen", verwaltung, new { entityType = "Vereinsdaten", entityId = 1 })).StatusCode,
            (await Sende(HttpMethod.Patch, "/dateianhaenge/kategorie", verwaltung, new { ids = new[] { frei, id }, kategorieId = kategorie })).StatusCode,
            (await Sende(HttpMethod.Post, "/dateianhaenge/loeschen", verwaltung, new { ids = new[] { frei, id } })).StatusCode,
        ];

        Assert.That(antworten, Is.All.EqualTo(HttpStatusCode.Forbidden));
        Assert.That((await Sende(HttpMethod.Get, $"/dateianhaenge/{frei}", admin)).StatusCode, Is.EqualTo(HttpStatusCode.OK), "Sammelvorgang darf nichts geloescht haben");
        Assert.That((await Sende(HttpMethod.Get, $"/dateianhaenge/{id}/download", verwaltung)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await Sende(HttpMethod.Delete, $"/dateianhaenge/{id}", admin)).StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    private async Task<T> Db<T>(Func<FortissimoDbContext, Task<T>> tun)
    {
        using var bereich = fabrik.Services.CreateScope();
        return await tun(bereich.ServiceProvider.GetRequiredService<FortissimoDbContext>());
    }

    /// <summary>Verifies that deleting a record cannot take a file of the club data along.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Ueber_Rechnung_Spielauftrag_und_Termin_verschwindet_keine_Vereinsdatei()
    {
        var datei = (await Json(await Hochladen(admin, "Vereinsdaten"))).GetProperty("id").GetInt32();
        var (terminId, rechnungId, auftragId) = await Db(async db =>
        {
            var termin = new Termin
            {
                Bezeichnung = "Fest", Datum = DateTime.UtcNow.AddDays(30), Status = TerminStatus.ANGEFRAGT,
                TerminartId = await db.Terminarten.Select(a => a.Id).FirstAsync(),
            };
            db.Termine.Add(termin);
            await db.SaveChangesAsync();
            var auftrag = new Spielauftrag { TerminId = termin.Id, DateianhangId = datei };
            db.Spielauftraege.Add(auftrag);
            await db.SaveChangesAsync();
            var zweiter = new Termin { Bezeichnung = "Feier", Datum = termin.Datum, Status = TerminStatus.ANGEFRAGT, TerminartId = termin.TerminartId };
            db.Termine.Add(zweiter);
            await db.SaveChangesAsync();
            var rechnung = new Rechnung { TerminId = zweiter.Id, BruttoCent = 100, SteuersatzProzent = 7, SteuerbetragCent = 7, DateianhangId = datei };
            db.Rechnungen.Add(rechnung);
            await db.SaveChangesAsync();
            return (termin.Id, rechnung.Id, auftrag.Id);
        });

        HttpStatusCode[] antworten =
        [
            (await Sende(HttpMethod.Delete, $"/rechnungen/{rechnungId}", verwaltung)).StatusCode,
            (await Sende(HttpMethod.Delete, $"/spielauftraege/{auftragId}", verwaltung)).StatusCode,
            (await Sende(HttpMethod.Delete, $"/termine/{terminId}", verwaltung)).StatusCode,
        ];

        Assert.That(antworten, Is.All.EqualTo(HttpStatusCode.Forbidden));
        Assert.That(await Db(db => db.Rechnungen.AnyAsync(r => r.Id == rechnungId)), Is.True, "nichts darf halb geloescht sein");
        Assert.That((await Sende(HttpMethod.Get, $"/dateianhaenge/{datei}", admin)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>Verifies that the logo is protected even if the file is not linked to the club data.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Das_Logo_aendert_nur_der_Administrator()
    {
        var logo = (await Json(await Hochladen(admin, null))).GetProperty("id").GetInt32();
        await Sende(HttpMethod.Patch, "/vereinsdaten", admin, new { logoDateianhangId = logo });

        var r = await Sende(HttpMethod.Delete, $"/dateianhaenge/{logo}", verwaltung);

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }
}
