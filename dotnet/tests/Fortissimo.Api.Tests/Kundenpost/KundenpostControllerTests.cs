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

namespace Fortissimo.Api.Tests.Kundenpost;

// Portiert aus kundenpost.controller.ts: Zwei Ressourcen ohne gemeinsame Route-Wurzel,
// Rollen ADMINISTRATOR/VERWALTUNG, POST -> 204 (explizites @HttpCode(NO_CONTENT) im TS-Original).
public class KundenpostControllerTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;
    private string adminToken = null!;
    private int kategorieId;
    private int terminartId;

    [OneTimeSetUp]
    public async Task Setup()
    {
        fabrik = await ApiFabrik.Neu("kundenpost-controller");
        client = fabrik.CreateClient();
        var r = await client.PostAsJsonAsync("/auth/login", new { email = "admin@test.local", password = "change-me-please" });
        adminToken = (await r.Content.ReadFromJsonAsync<TokenPaar>())!.AccessToken;

        (kategorieId, terminartId) = await MitDb(async db =>
        {
            var kat = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "dateikategorien" && w.Wert == "Dokument")).Id;
            var terminart = new Terminart { Wert = "Auftritt-Kundenpost" };
            db.Terminarten.Add(terminart);
            await db.SaveChangesAsync();
            return (kat, terminart.Id);
        });
    }

    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    private async Task<T> MitDb<T>(Func<FortissimoDbContext, Task<T>> aktion)
    {
        using var scope = fabrik.Services.CreateScope();
        return await aktion(scope.ServiceProvider.GetRequiredService<FortissimoDbContext>());
    }

    private HttpRequestMessage Anfrage(HttpMethod methode, string pfad, string token, object? rumpf = null)
    {
        var req = new HttpRequestMessage(methode, pfad);
        if (rumpf is not null) req.Content = JsonContent.Create(rumpf);
        req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    /// Legt Termin+Kunde+Dateianhang (im SpeicherFake) an und daran haengend einen
    /// Spielauftrag oder eine Rechnung - je nachdem, was `mitRechnung` sagt.
    private async Task<(int SpielauftragId, int RechnungId, string KundeEmail)> NeuerVorgang(string namenszusatz)
    {
        return await MitDb(async db =>
        {
            var kunde = new Kunde { Name = $"Kunde-{namenszusatz}", Email = $"{namenszusatz}@example.de", Ansprechpartner = "Herr Test" };
            db.Kunden.Add(kunde);
            var termin = new Termin { Bezeichnung = $"Termin-{namenszusatz}", Datum = new DateTime(2026, 6, 14), TerminartId = terminartId, Kunde = kunde };
            db.Termine.Add(termin);
            await db.SaveChangesAsync();

            var storageKeySpielauftrag = Guid.NewGuid().ToString();
            fabrik.Speicher.Objekte[storageKeySpielauftrag] = ("%PDF-1.4 spielauftrag"u8.ToArray(), "application/pdf");
            var dateianhangSpielauftrag = new Dateianhang { Dateiname = "spielauftrag.pdf", MimeType = "application/pdf", GroesseBytes = 1, StorageKey = storageKeySpielauftrag, KategorieId = kategorieId };
            db.Dateianhaenge.Add(dateianhangSpielauftrag);
            await db.SaveChangesAsync();
            var spielauftrag = new Spielauftrag { TerminId = termin.Id, Status = SpielauftragStatus.ERSTELLT, DateianhangId = dateianhangSpielauftrag.Id };
            db.Spielauftraege.Add(spielauftrag);

            var storageKeyRechnung = Guid.NewGuid().ToString();
            fabrik.Speicher.Objekte[storageKeyRechnung] = ("%PDF-1.4 rechnung"u8.ToArray(), "application/pdf");
            var dateianhangRechnung = new Dateianhang { Dateiname = "rechnung.pdf", MimeType = "application/pdf", GroesseBytes = 1, StorageKey = storageKeyRechnung, KategorieId = kategorieId };
            db.Dateianhaenge.Add(dateianhangRechnung);
            await db.SaveChangesAsync();
            var rechnung = new Rechnung { TerminId = termin.Id, BruttoCent = 10000, SteuersatzProzent = 7, SteuerbetragCent = 654, Status = RechnungStatus.OFFEN, DateianhangId = dateianhangRechnung.Id };
            db.Rechnungen.Add(rechnung);
            await db.SaveChangesAsync();

            return (spielauftrag.Id, rechnung.Id, kunde.Email!);
        });
    }

    // --- Rollen ---

    [Test]
    public async Task Ohne_Token_liefert_401()
    {
        var r = await client.GetAsync("/spielauftraege/1/mailentwurf");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Als_Mitglied_liefert_403()
    {
        var mitgliedToken = await Rollen.Token(client, adminToken, "mitglied-kundenpost@example.org", Role.MITGLIED);
        using var req = Anfrage(HttpMethod.Get, "/spielauftraege/1/mailentwurf", mitgliedToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    // --- Spielauftrag ---

    [Test]
    public async Task Mailentwurf_Spielauftrag_liefert_200_mit_Empfaenger_Betreff_und_Text()
    {
        var (spielauftragId, _, kundeEmail) = await NeuerVorgang("entwurf-sa");
        using var req = Anfrage(HttpMethod.Get, $"/spielauftraege/{spielauftragId}/mailentwurf", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("empfaenger").GetString(), Is.EqualTo(kundeEmail));
        Assert.That(j.GetProperty("betreff").GetString(), Does.Contain("Spielauftrag"));
    }

    [Test]
    public async Task Mailentwurf_Spielauftrag_unbekannt_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Get, "/spielauftraege/999999/mailentwurf", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Senden_Spielauftrag_liefert_204_und_verschickt_die_Mail()
    {
        var (spielauftragId, _, kundeEmail) = await NeuerVorgang("senden-sa");
        fabrik.Mail.Gesendet.Clear();

        using var req = Anfrage(HttpMethod.Post, $"/spielauftraege/{spielauftragId}/senden", adminToken, new { betreff = "Ihr Spielauftrag", text = "Anbei der Auftrag." });
        var r = await client.SendAsync(req);

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(fabrik.Mail.Gesendet, Has.Count.EqualTo(1));
        Assert.That(fabrik.Mail.Gesendet[0].An, Is.EqualTo(kundeEmail));
        Assert.That(fabrik.Mail.Gesendet[0].Anhang!.Dateiname, Is.EqualTo("spielauftrag.pdf"));

        var status = await MitDb(async db => (await db.Spielauftraege.AsNoTracking().SingleAsync(s => s.Id == spielauftragId)).Status);
        Assert.That(status, Is.EqualTo(SpielauftragStatus.VERSENDET));
    }

    [Test]
    public async Task Senden_Spielauftrag_ohne_Rumpf_liefert_400()
    {
        var (spielauftragId, _, _) = await NeuerVorgang("senden-sa-leer");
        using var req = Anfrage(HttpMethod.Post, $"/spielauftraege/{spielauftragId}/senden", adminToken, new { });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    // --- Rechnung ---

    [Test]
    public async Task Mailentwurf_Rechnung_liefert_200_mit_Empfaenger_Betreff_und_Text()
    {
        var (_, rechnungId, kundeEmail) = await NeuerVorgang("entwurf-re");
        using var req = Anfrage(HttpMethod.Get, $"/rechnungen/{rechnungId}/mailentwurf", adminToken);
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var j = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(j.GetProperty("empfaenger").GetString(), Is.EqualTo(kundeEmail));
        Assert.That(j.GetProperty("betreff").GetString(), Does.Contain("Rechnung"));
    }

    [Test]
    public async Task Senden_Rechnung_liefert_204_und_verschickt_die_Mail_ohne_Statuswechsel()
    {
        var (_, rechnungId, kundeEmail) = await NeuerVorgang("senden-re");
        fabrik.Mail.Gesendet.Clear();

        using var req = Anfrage(HttpMethod.Post, $"/rechnungen/{rechnungId}/senden", adminToken, new { betreff = "Ihre Rechnung", text = "Anbei die Rechnung." });
        var r = await client.SendAsync(req);

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(fabrik.Mail.Gesendet, Has.Count.EqualTo(1));
        Assert.That(fabrik.Mail.Gesendet[0].An, Is.EqualTo(kundeEmail));

        var status = await MitDb(async db => (await db.Rechnungen.AsNoTracking().SingleAsync(x => x.Id == rechnungId)).Status);
        Assert.That(status, Is.EqualTo(RechnungStatus.OFFEN), "kein Statuswechsel beim Versand einer Rechnung");
    }

    [Test]
    public async Task Senden_Rechnung_unbekannt_liefert_404()
    {
        using var req = Anfrage(HttpMethod.Post, "/rechnungen/999999/senden", adminToken, new { betreff = "B", text = "T" });
        var r = await client.SendAsync(req);
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
