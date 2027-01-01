using Fortissimo.Api.Benachrichtigungen;
using Fortissimo.Api.Common;
using Fortissimo.Api.Termine;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fortissimo.Api.Tests.Termine;

/// <summary>
/// Prüft die Vorabbenachrichtigung: wer sie bekommt, was drinsteht, dass sie wiederholbar ist und dass sie die
/// Erinnerungsautomatik nicht berührt.
/// </summary>
public class VorabbenachrichtigungServiceTests
{
    private Testdatenbank datenbank = null!;
    private FortissimoDbContext db = null!;
    private MailFake mail = null!;
    private VorabbenachrichtigungService service = null!;
    private int terminartId;
    private int mitgliedsstatusId;
    private int adminUserId;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("vorabbenachrichtigung");

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        mitgliedsstatusId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").FirstAsync()).Id;
        var art = new Terminart { Wert = "Auftritt" };
        db.Terminarten.Add(art);
        await db.SaveChangesAsync();
        terminartId = art.Id;
        adminUserId = (await db.Users.FirstAsync()).Id;

        mail = new MailFake();
        var benachrichtigung = new BenachrichtigungService(db, mail, new PushFake(), TestKonfiguration.Mit(), NullLogger<BenachrichtigungService>.Instance);
        service = new VorabbenachrichtigungService(db, benachrichtigung);
    }

    private async Task<int> NeuerTermin(TerminStatus status = TerminStatus.BESTAETIGT)
    {
        var t = new Termin
        {
            Bezeichnung = "Frühlingsfest", Datum = new DateTime(2026, 6, 14, 0, 0, 0, DateTimeKind.Utc), TerminartId = terminartId, Status = status,
            Treffpunkt = "Vereinsheim", TreffpunktUhrzeit = "09:30", Auftrittsort = "Marktplatz", AuftrittsortUhrzeit = "11:00",
        };
        db.Termine.Add(t);
        await db.SaveChangesAsync();
        return t.Id;
    }

    private async Task<int> NeueZusage(int terminId, ZusageStatus status = ZusageStatus.OFFEN)
    {
        var m = new Mitglied { Vorname = "Max", Nachname = $"M-{Guid.NewGuid():N}", MitgliedsstatusId = mitgliedsstatusId, Email = $"{Guid.NewGuid():N}@example.de" };
        db.Mitglieder.Add(m);
        await db.SaveChangesAsync();
        db.TerminZusagen.Add(new TerminZusage { TerminId = terminId, MitgliedId = m.Id, Uuid = Guid.NewGuid().ToString(), Status = status });
        await db.SaveChangesAsync();
        return m.Id;
    }

    /// <summary>Alle Mitglieder mit einer Zusage erhalten die Nachricht, unabhängig vom Antwortstand.</summary>
    [Test]
    public async Task Geht_an_alle_Zusagen_egal_ob_offen_zugesagt_oder_abgesagt()
    {
        var id = await NeuerTermin();
        var offen = await NeueZusage(id, ZusageStatus.OFFEN);
        var zugesagt = await NeueZusage(id, ZusageStatus.ZUGESAGT);
        var abgesagt = await NeueZusage(id, ZusageStatus.ABGESAGT);
        await NeueZusage(await NeuerTermin());

        var ergebnis = await service.Sende(id, null, adminUserId);

        var nachricht = await db.Nachrichten.Include(n => n.NachrichtEmpfaenger).SingleAsync();
        Assert.Multiple(() =>
        {
            Assert.That(ergebnis.Empfaenger, Is.EqualTo(3));
            Assert.That(nachricht.NachrichtEmpfaenger.Select(e => e.MitgliedId), Is.EquivalentTo(new[] { offen, zugesagt, abgesagt }));
            Assert.That(nachricht.ErstelltVonUserId, Is.EqualTo(adminUserId));
            Assert.That(nachricht.Kanaele, Is.EquivalentTo(new[] { NachrichtKanal.PUSH, NachrichtKanal.EMAIL }));
        });
    }

    /// <summary>Es ist eine einzige gemeinsame Nachricht und sie wird per E-Mail zugestellt.</summary>
    [Test]
    public async Task Ist_eine_gemeinsame_Nachricht_und_wird_per_Mail_zugestellt()
    {
        var id = await NeuerTermin();
        await NeueZusage(id);
        await NeueZusage(id);

        await service.Sende(id, null, adminUserId);

        Assert.That(await db.Nachrichten.CountAsync(), Is.EqualTo(1));
        Assert.That(mail.Gesendet, Has.Count.EqualTo(2));
        Assert.That(mail.Gesendet.Select(m => m.Betreff).Distinct(), Is.EqualTo(new[] { "Vorabinformation: Frühlingsfest am 14.06.2026" }));
    }

    /// <summary>Der Vortext steht vor den Termindetails; ohne Vortext beginnt der Text mit der Überschrift.</summary>
    [Test]
    public async Task Der_Vortext_steht_vor_den_Termindetails()
    {
        var id = await NeuerTermin();
        await NeueZusage(id);

        await service.Sende(id, "Bitte vormerken!", adminUserId);

        var text = (await db.Nachrichten.SingleAsync()).Text;
        Assert.That(text, Does.StartWith("Bitte vormerken!\n\nVorabinformation zu einem Termin:"));
        Assert.That(text, Does.Contain("Treffpunkt: Vereinsheim, 09:30 Uhr"));
    }

    /// <summary>Es gibt keinen Kalenderanhang.</summary>
    [Test]
    public async Task Hat_keinen_Kalenderanhang()
    {
        var id = await NeuerTermin();
        await NeueZusage(id);

        await service.Sende(id, null, adminUserId);

        var nachricht = await db.Nachrichten.SingleAsync();
        Assert.That(nachricht.AnhangDateiname, Is.Null);
        Assert.That(nachricht.AnhangInhalt, Is.Null);
        Assert.That(mail.Gesendet.All(m => m.Anhang is null), Is.True);
    }

    /// <summary>Beliebig oft sendbar: Jeder Aufruf erzeugt eine eigene Nachricht, ohne Sperre.</summary>
    [Test]
    public async Task Ist_beliebig_oft_wiederholbar()
    {
        var id = await NeuerTermin();
        await NeueZusage(id);

        await service.Sende(id, "Erste", adminUserId);
        await service.Sende(id, "Zweite", adminUserId);
        await service.Sende(id, null, adminUserId);

        Assert.That(await db.Nachrichten.CountAsync(), Is.EqualTo(3));
    }

    /// <summary>Die Erinnerungsautomatik bleibt unberührt: Der Vermerk „Erinnerung vor Termin gesendet“ wird nicht gesetzt.</summary>
    [Test]
    public async Task Beruehrt_die_Erinnerungsautomatik_nicht()
    {
        var id = await NeuerTermin();
        await NeueZusage(id);

        await service.Sende(id, null, adminUserId);

        var termin = await db.Termine.AsNoTracking().SingleAsync(t => t.Id == id);
        Assert.That(termin.ErinnerungVorTerminGesendetAm, Is.Null);
        Assert.That(await db.ZusageErinnerungen.AnyAsync(), Is.False);
    }

    /// <summary>Ein stornierter Termin wird nicht angekündigt.</summary>
    [Test]
    public async Task Ein_stornierter_Termin_ergibt_409()
    {
        var id = await NeuerTermin(TerminStatus.STORNIERT);
        await NeueZusage(id);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Sende(id, null, adminUserId));

        Assert.That(fehler!.StatusCode, Is.EqualTo(409));
        Assert.That(await db.Nachrichten.AnyAsync(), Is.False);
    }

    /// <summary>Ohne erzeugte Zusagen gibt es niemanden zu benachrichtigen: klare Meldung statt leerem Versand.</summary>
    [Test]
    public async Task Ohne_Zusagen_ergibt_409_und_es_entsteht_keine_Nachricht()
    {
        var id = await NeuerTermin();

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Sende(id, null, adminUserId));

        Assert.That(fehler!.StatusCode, Is.EqualTo(409));
        Assert.That(await db.Nachrichten.AnyAsync(), Is.False);
    }

    /// <summary>Ein unbekannter Termin ergibt 404.</summary>
    [Test]
    public void Ein_unbekannter_Termin_ergibt_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Sende(999999, null, adminUserId))!.StatusCode, Is.EqualTo(404));

    /// <summary>Die Vorschau nennt Empfängerzahl, Betreff und Text, versendet aber nichts.</summary>
    [Test]
    public async Task Die_Vorschau_versendet_nichts()
    {
        var id = await NeuerTermin();
        await NeueZusage(id);
        await NeueZusage(id, ZusageStatus.ABGESAGT);

        var vorschau = await service.Vorschau(id, "Hinweis");

        Assert.Multiple(async () =>
        {
            Assert.That(vorschau.Empfaenger, Is.EqualTo(2));
            Assert.That(vorschau.Betreff, Is.EqualTo("Vorabinformation: Frühlingsfest am 14.06.2026"));
            Assert.That(vorschau.Text, Does.StartWith("Hinweis"));
            Assert.That(await db.Nachrichten.AnyAsync(), Is.False);
            Assert.That(mail.Gesendet, Is.Empty);
        });
    }

    /// <summary>Die Vorschau lehnt dieselben Fälle ab wie der Versand.</summary>
    [Test]
    public async Task Die_Vorschau_lehnt_Storno_und_fehlende_Zusagen_ab()
    {
        var storniert = await NeuerTermin(TerminStatus.STORNIERT);
        await NeueZusage(storniert);
        var leer = await NeuerTermin();

        Assert.ThrowsAsync<HttpFehler>(() => service.Vorschau(storniert, null));
        Assert.ThrowsAsync<HttpFehler>(() => service.Vorschau(leer, null));
    }
}
