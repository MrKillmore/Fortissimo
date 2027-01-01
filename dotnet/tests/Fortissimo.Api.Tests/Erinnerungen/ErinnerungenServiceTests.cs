using Fortissimo.Api.Benachrichtigungen;
using Fortissimo.Api.Erinnerungen;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Api.Zeitplan;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Erinnerungen;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fortissimo.Api.Tests.Erinnerungen;

// Portiert aus erinnerungen.service.spec.ts. Anders als die TS-Fassung (Prisma komplett
// gemockt) laeuft das hier gegen eine echte Datenbank, mit MailFake statt SMTP
// (Projektkonvention, siehe BenachrichtigungServiceTests) - die Fachregeln sind
// identisch, nur die Beobachtungsart aendert sich: statt Mock-Aufrufargumente zu
// pruefen, wird der DB-Endzustand geprueft.
public class ErinnerungenServiceTests
{
    private FortissimoDbContext db = null!;
    private ErinnerungenService service = null!;
    private int terminartId;
    private int mitgliedsstatusId;

    private static readonly DateTime Jetzt = new(2026, 8, 28, 7, 0, 0, DateTimeKind.Utc);

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("erinnerungen");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        mitgliedsstatusId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").FirstAsync()).Id;

        var terminart = new Terminart { Wert = "Auftritt-Erinnerungen" };
        db.Terminarten.Add(terminart);
        await db.SaveChangesAsync();
        terminartId = terminart.Id;

        var benachrichtigung = new BenachrichtigungService(db, new MailFake(), new PushFake(), TestKonfiguration.Mit(), NullLogger<BenachrichtigungService>.Instance);
        service = new ErinnerungenService(db, benachrichtigung, TestKonfiguration.Mit(), new LaufOptionen(db));
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    private async Task<int> NeuerTermin(DateTime? datum = null, DateTime? zusageAblaufdatum = null, string bezeichnung = "Frühlingsfest", TerminStatus status = TerminStatus.BESTAETIGT)
    {
        var t = new Termin { Bezeichnung = bezeichnung, Datum = datum ?? new DateTime(2026, 8, 30, 0, 0, 0, DateTimeKind.Utc), TerminartId = terminartId, ZusageAblaufdatum = zusageAblaufdatum, Status = status };
        db.Termine.Add(t);
        await db.SaveChangesAsync();
        return t.Id;
    }

    private async Task<int> NeuesMitglied(string nachname = "Mustermann")
    {
        var m = new Mitglied { Vorname = "Max", Nachname = $"{nachname}-{Guid.NewGuid():N}", MitgliedsstatusId = mitgliedsstatusId, Email = $"{Guid.NewGuid():N}@example.de" };
        db.Mitglieder.Add(m);
        await db.SaveChangesAsync();
        return m.Id;
    }

    private async Task<int> NeueZusage(int terminId, int mitgliedId, ZusageStatus status = ZusageStatus.OFFEN)
    {
        var z = new TerminZusage { TerminId = terminId, MitgliedId = mitgliedId, Uuid = Guid.NewGuid().ToString(), Status = status };
        db.TerminZusagen.Add(z);
        await db.SaveChangesAsync();
        return z.Id;
    }

    private async Task NeueErinnerung(int terminZusageId, DateTime gesendetAm)
    {
        db.ZusageErinnerungen.Add(new ZusageErinnerung { TerminZusageId = terminZusageId, GesendetAm = gesendetAm });
        await db.SaveChangesAsync();
    }

    private async Task Stelle(string option, int wert)
    {
        db.Zeitplanoptionen.Add(new Zeitplanoption { Lauf = ErinnerungenLauf.Schluessel, Option = option, Wert = wert });
        await db.SaveChangesAsync();
    }

    [Test]
    public async Task Eigene_Abstaende_aus_den_Optionen_steuern_die_Faelligkeit()
    {
        // Frist weit in der Zukunft: Mit der Vorgabe (alle 7 Tage) waere die Zusage nach 10 Tagen faellig.
        await Stelle(ErinnerungenLauf.OptionAbstandWeit, 20);
        var mitgliedId = await NeuesMitglied();
        var terminId = await NeuerTermin(zusageAblaufdatum: new DateTime(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        var zusageId = await NeueZusage(terminId, mitgliedId);
        await NeueErinnerung(zusageId, Jetzt.AddDays(-10));

        Assert.That(await service.ZusageErinnerungen(Jetzt), Is.EqualTo(new ZusageErinnerungErgebnisDto(0, 0)), "10 Tage sind weniger als die eingestellten 20");

        db.ZusageErinnerungen.RemoveRange(db.ZusageErinnerungen);
        await db.SaveChangesAsync();
        await NeueErinnerung(zusageId, Jetzt.AddDays(-21));

        Assert.That(await service.ZusageErinnerungen(Jetzt), Is.EqualTo(new ZusageErinnerungErgebnisDto(1, 1)), "21 Tage sind mehr als 20");
    }

    [Test]
    public async Task Terminerinnerung_ausgeschaltet_verschickt_nichts_und_setzt_keinen_Versandvermerk()
    {
        await Stelle(ErinnerungenLauf.OptionErinnerungVorTermin, 0);
        var (terminId, _, _) = await TerminMitZweiZusagern();

        var ergebnis = await service.TerminErinnerungen(Jetzt);

        Assert.That(ergebnis, Is.EqualTo(new TerminErinnerungErgebnisDto(0, 0)));
        Assert.That(await db.Nachrichten.CountAsync(), Is.EqualTo(0));
        var termin = await db.Termine.AsNoTracking().SingleAsync(t => t.Id == terminId);
        Assert.That(termin.ErinnerungVorTerminGesendetAm, Is.Null);
    }

    [Test]
    public async Task Wieder_eingeschaltet_geht_die_Terminerinnerung_noch_raus()
    {
        await Stelle(ErinnerungenLauf.OptionErinnerungVorTermin, 0);
        await TerminMitZweiZusagern();
        await service.TerminErinnerungen(Jetzt);

        db.Zeitplanoptionen.RemoveRange(db.Zeitplanoptionen);
        await db.SaveChangesAsync();
        var ergebnis = await service.TerminErinnerungen(Jetzt);

        Assert.That(ergebnis, Is.EqualTo(new TerminErinnerungErgebnisDto(1, 2)));
    }

    // --- ZusageErinnerungen ---

    [Test]
    public async Task Legt_je_Mitglied_eine_Nachricht_an_nicht_je_Termin()
    {
        var mitgliedId = await NeuesMitglied();
        var terminA = await NeuerTermin(zusageAblaufdatum: new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));
        var terminB = await NeuerTermin(bezeichnung: "Umzug", zusageAblaufdatum: new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));
        await NeueZusage(terminA, mitgliedId);
        await NeueZusage(terminB, mitgliedId);

        var ergebnis = await service.ZusageErinnerungen(Jetzt);

        Assert.That(ergebnis, Is.EqualTo(new ZusageErinnerungErgebnisDto(1, 2)));
        Assert.That(await db.Nachrichten.CountAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task Legt_die_Nachricht_ohne_menschlichen_Absender_an()
    {
        var mitgliedId = await NeuesMitglied();
        var terminId = await NeuerTermin(zusageAblaufdatum: new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));
        await NeueZusage(terminId, mitgliedId);

        await service.ZusageErinnerungen(Jetzt);

        Assert.That((await db.Nachrichten.SingleAsync()).ErstelltVonUserId, Is.Null);
    }

    [Test]
    public async Task Stoesst_die_Zustellung_fuer_jede_angelegte_Nachricht_an()
    {
        var mitgliedId = await NeuesMitglied();
        var terminId = await NeuerTermin(zusageAblaufdatum: new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));
        await NeueZusage(terminId, mitgliedId);

        await service.ZusageErinnerungen(Jetzt);

        // Beobachtbar an den Zustellzeilen, die BenachrichtigungService.Zustellen
        // anlegt - nur eine echte Zustellung schreibt diese.
        Assert.That(await db.NachrichtZustellungen.CountAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task Schreibt_fuer_jede_gemahnte_Zusage_einen_Erinnerungseintrag()
    {
        var mitgliedId = await NeuesMitglied();
        var terminA = await NeuerTermin(zusageAblaufdatum: new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));
        var terminB = await NeuerTermin(bezeichnung: "Umzug", zusageAblaufdatum: new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));
        var zusageA = await NeueZusage(terminA, mitgliedId);
        var zusageB = await NeueZusage(terminB, mitgliedId);

        await service.ZusageErinnerungen(Jetzt);

        var terminZusageIds = await db.ZusageErinnerungen.Select(e => e.TerminZusageId).ToListAsync();
        Assert.That(terminZusageIds, Is.EquivalentTo(new[] { zusageA, zusageB }));
    }

    [Test]
    public async Task Ueberspringt_Zusagen_deren_Abstand_noch_nicht_erreicht_ist()
    {
        // Frist weit in der Zukunft (> 90 Tage Rest ab Jetzt) -> Abstand 42 Tage; zuletzt
        // vor einem Tag gemahnt -> noch nicht faellig.
        var mitgliedId = await NeuesMitglied();
        var terminId = await NeuerTermin(zusageAblaufdatum: new DateTime(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        var zusageId = await NeueZusage(terminId, mitgliedId);
        await NeueErinnerung(zusageId, Jetzt.AddDays(-1));

        var ergebnis = await service.ZusageErinnerungen(Jetzt);

        Assert.That(ergebnis, Is.EqualTo(new ZusageErinnerungErgebnisDto(0, 0)));
        Assert.That(await db.Nachrichten.CountAsync(), Is.EqualTo(0));
    }

    [Test]
    public async Task Mahnt_beim_Anstoss_aus_einem_Termin_auch_nicht_faellige_Zusagen_und_filtert_auf_den_Termin()
    {
        // Dieselbe kuerzlich erinnerte Zusage, die der taegliche Lauf ueberspringen
        // wuerde - aus dem Termin heraus wird sie trotzdem gemahnt (bewusste Einzelaktion).
        var mitgliedId = await NeuesMitglied();
        var terminId = await NeuerTermin(zusageAblaufdatum: new DateTime(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        var andererTerminId = await NeuerTermin(bezeichnung: "Anderer Termin", zusageAblaufdatum: new DateTime(2027, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        var zusageId = await NeueZusage(terminId, mitgliedId);
        await NeueZusage(andererTerminId, mitgliedId);
        await NeueErinnerung(zusageId, Jetzt.AddDays(-1));

        var ergebnis = await service.ZusageErinnerungen(Jetzt, terminId);

        Assert.That(ergebnis, Is.EqualTo(new ZusageErinnerungErgebnisDto(1, 1)));
        Assert.That(await db.Nachrichten.CountAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task Mahnt_nach_Ablauf_der_Frist_nicht_mehr()
    {
        var mitgliedId = await NeuesMitglied();
        var terminId = await NeuerTermin(datum: new DateTime(2026, 8, 20, 0, 0, 0, DateTimeKind.Utc), zusageAblaufdatum: new DateTime(2026, 8, 20, 0, 0, 0, DateTimeKind.Utc));
        await NeueZusage(terminId, mitgliedId);

        await service.ZusageErinnerungen(Jetzt);

        Assert.That(await db.Nachrichten.CountAsync(), Is.EqualTo(0));
    }

    [Test]
    public async Task Ein_stornierter_Termin_mahnt_seine_offenen_Zusagen_nicht_mehr()
    {
        var mitgliedId = await NeuesMitglied();
        var frist = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var abgesagt = await NeuerTermin(zusageAblaufdatum: frist, status: TerminStatus.STORNIERT);
        await NeueZusage(abgesagt, mitgliedId);

        var ergebnis = await service.ZusageErinnerungen(Jetzt);

        Assert.That(ergebnis, Is.EqualTo(new ZusageErinnerungErgebnisDto(0, 0)));
        Assert.That(await db.Nachrichten.CountAsync(), Is.Zero);
    }

    [Test]
    public async Task Ein_stornierter_Termin_faellt_auch_beim_Anstoss_aus_dem_Termin_heraus_weg()
    {
        var mitgliedId = await NeuesMitglied();
        var frist = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var abgesagt = await NeuerTermin(zusageAblaufdatum: frist, status: TerminStatus.STORNIERT);
        await NeueZusage(abgesagt, mitgliedId);

        // Der Einzelanstoss umgeht die Staffelung - er darf die Stornierung nicht mit umgehen.
        var ergebnis = await service.ZusageErinnerungen(Jetzt, abgesagt);

        Assert.That(ergebnis, Is.EqualTo(new ZusageErinnerungErgebnisDto(0, 0)));
        Assert.That(await db.Nachrichten.CountAsync(), Is.Zero);
    }

    [Test]
    public async Task Neben_einem_stornierten_Termin_wird_der_gueltige_weiter_gemahnt()
    {
        var mitgliedId = await NeuesMitglied();
        var frist = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        var abgesagt = await NeuerTermin(zusageAblaufdatum: frist, bezeichnung: "Abgesagt", status: TerminStatus.STORNIERT);
        var gueltig = await NeuerTermin(zusageAblaufdatum: frist, bezeichnung: "Findet statt");
        await NeueZusage(abgesagt, mitgliedId);
        await NeueZusage(gueltig, mitgliedId);

        var ergebnis = await service.ZusageErinnerungen(Jetzt);

        Assert.That(ergebnis, Is.EqualTo(new ZusageErinnerungErgebnisDto(1, 1)));
        var nachricht = await db.Nachrichten.SingleAsync();
        Assert.That(nachricht.Text, Does.Contain("Findet statt"));
        Assert.That(nachricht.Text, Does.Not.Contain("Abgesagt"));
    }

    // --- TerminErinnerungen ---

    private async Task<(int TerminId, int MitgliedA, int MitgliedB)> TerminMitZweiZusagern(
        DateTime? datum = null, TerminStatus status = TerminStatus.BESTAETIGT)
    {
        var terminId = await NeuerTermin(datum, status: status);
        var a = await NeuesMitglied("A");
        var b = await NeuesMitglied("B");
        await NeueZusage(terminId, a, ZusageStatus.ZUGESAGT);
        await NeueZusage(terminId, b, ZusageStatus.ZUGESAGT);
        return (terminId, a, b);
    }

    [Test]
    public async Task Schickt_eine_Nachricht_je_Termin_an_alle_Zusager()
    {
        await TerminMitZweiZusagern();

        var ergebnis = await service.TerminErinnerungen(Jetzt);

        Assert.That(ergebnis, Is.EqualTo(new TerminErinnerungErgebnisDto(1, 2)));
        Assert.That(await db.Nachrichten.CountAsync(), Is.EqualTo(1));
        Assert.That(await db.NachrichtEmpfaenger.CountAsync(), Is.EqualTo(2));
    }

    [Test]
    public async Task Ein_stornierter_Termin_erinnert_seine_Zusager_nicht()
    {
        await TerminMitZweiZusagern(status: TerminStatus.STORNIERT);

        var ergebnis = await service.TerminErinnerungen(Jetzt);

        Assert.That(ergebnis, Is.EqualTo(new TerminErinnerungErgebnisDto(0, 0)));
        Assert.That(await db.Nachrichten.CountAsync(), Is.Zero);
    }

    [Test]
    public async Task Der_Versandvermerk_bleibt_beim_stornierten_Termin_leer_damit_er_nach_der_Ruecknahme_noch_erinnert()
    {
        var (terminId, _, _) = await TerminMitZweiZusagern(status: TerminStatus.STORNIERT);

        await service.TerminErinnerungen(Jetzt);

        // Wird die Stornierung zurueckgenommen, soll die Erinnerung noch rausgehen koennen -
        // ein gesetzter Vermerk haette sie dauerhaft verschluckt.
        var termin = await db.Termine.SingleAsync(t => t.Id == terminId);
        Assert.That(termin.ErinnerungVorTerminGesendetAm, Is.Null);
    }

    [Test]
    public async Task Haengt_den_Kalendereintrag_an()
    {
        await TerminMitZweiZusagern();

        await service.TerminErinnerungen(Jetzt);

        var nachricht = await db.Nachrichten.SingleAsync();
        Assert.That(nachricht.AnhangDateiname, Is.EqualTo("termin.ics"));
        Assert.That(nachricht.AnhangMimeType, Is.EqualTo("text/calendar; charset=utf-8"));
        Assert.That(nachricht.AnhangInhalt, Does.Contain("BEGIN:VCALENDAR"));
    }

    [Test]
    public async Task Vermerkt_den_Versand_am_Termin_damit_er_sich_nicht_taeglich_wiederholt()
    {
        var (terminId, _, _) = await TerminMitZweiZusagern();

        await service.TerminErinnerungen(Jetzt);

        var termin = await db.Termine.AsNoTracking().SingleAsync(t => t.Id == terminId);
        Assert.That(termin.ErinnerungVorTerminGesendetAm, Is.Not.Null);
    }

    [Test]
    public async Task Ueberspringt_Termine_ohne_Zusager_vermerkt_sie_aber_als_erledigt()
    {
        var terminId = await NeuerTermin();

        var ergebnis = await service.TerminErinnerungen(Jetzt);

        Assert.That(ergebnis, Is.EqualTo(new TerminErinnerungErgebnisDto(0, 0)));
        Assert.That(await db.Nachrichten.CountAsync(), Is.EqualTo(0));
        var termin = await db.Termine.AsNoTracking().SingleAsync(t => t.Id == terminId);
        Assert.That(termin.ErinnerungVorTerminGesendetAm, Is.Not.Null);
    }

    [Test]
    public async Task Erinnert_nur_an_Termine_innerhalb_des_Vorlauf_Fensters()
    {
        var zuFrueh = await NeuerTermin(new DateTime(2026, 9, 5, 0, 0, 0, DateTimeKind.Utc)); // > 3 Tage entfernt
        var zuSpaet = await NeuerTermin(new DateTime(2026, 8, 27, 0, 0, 0, DateTimeKind.Utc)); // bereits vorbei

        await service.TerminErinnerungen(Jetzt);

        var termine = await db.Termine.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.ErinnerungVorTerminGesendetAm);
        Assert.That(termine[zuFrueh], Is.Null, "ausserhalb des Vorlauf-Fensters darf der Termin nicht angefasst werden");
        Assert.That(termine[zuSpaet], Is.Null, "ein bereits vergangener Termin darf nicht angefasst werden");
    }

    // Review-relevante Regel (siehe Antwortfrist.cs / ZusagenRepository.FindKandidatenIds):
    // "heute" fuer das Vorlauf-Fenster muss in Europe/Berlin bestimmt werden, nicht ueber
    // jetzt.Date (UTC). jetztUtc liegt hier auf 2026-07-14T22:30Z - in Berlin (CEST, +2h)
    // bereits 2026-07-15T00:30. Ein Termin auf 2026-07-14 ist damit in Berlin bereits
    // vorbei (Berlin-"gestern") und darf nicht mehr ins Vorlauf-Fenster fallen; ein Termin
    // auf 2026-07-15 (Berlin-"heute") muss es dagegen tun. Mit `jetzt.Date` (UTC) statt der
    // Berlin-Umrechnung waere "heute" faelschlich der 14. - der erste Assert unten wuerde
    // dann fehlschlagen (der vergangene Termin bekaeme faelschlich eine Erinnerung).
    [Test]
    public async Task TerminErinnerungen_verwendet_den_Kalendertag_in_Berlin_nicht_UTC_im_Sommer()
    {
        var jetztInnerhalbDesBerliner_00_02_Uhr_Fensters = new DateTime(2026, 7, 14, 22, 30, 0, DateTimeKind.Utc);
        var (berlinGestern, _, _) = await TerminMitZweiZusagern(new DateTime(2026, 7, 14, 0, 0, 0, DateTimeKind.Utc));
        var (berlinHeute, _, _) = await TerminMitZweiZusagern(new DateTime(2026, 7, 15, 0, 0, 0, DateTimeKind.Utc));

        await service.TerminErinnerungen(jetztInnerhalbDesBerliner_00_02_Uhr_Fensters);

        var gestern = await db.Termine.AsNoTracking().SingleAsync(t => t.Id == berlinGestern);
        var heute = await db.Termine.AsNoTracking().SingleAsync(t => t.Id == berlinHeute);
        Assert.That(gestern.ErinnerungVorTerminGesendetAm, Is.Null, "ein bereits vergangener Termin (Berlin-gestern) darf nicht ins Vorlauf-Fenster fallen");
        Assert.That(heute.ErinnerungVorTerminGesendetAm, Is.Not.Null);
    }

    // Gegenprobe zum Sommer-Test mit dem Winter-Offset (CET, +1h): 2026-01-14T23:30Z ist
    // in Berlin bereits 2026-01-15T00:30 - dieselbe Grenze, anderes Vorzeichen der
    // DST-Verschiebung, damit die Berlin-Umrechnung nicht zufaellig nur im Sommer stimmt.
    [Test]
    public async Task TerminErinnerungen_verwendet_den_Kalendertag_in_Berlin_nicht_UTC_im_Winter()
    {
        var jetztInnerhalbDesBerliner_00_02_Uhr_Fensters = new DateTime(2026, 1, 14, 23, 30, 0, DateTimeKind.Utc);
        var (berlinGestern, _, _) = await TerminMitZweiZusagern(new DateTime(2026, 1, 14, 0, 0, 0, DateTimeKind.Utc));
        var (berlinHeute, _, _) = await TerminMitZweiZusagern(new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc));

        await service.TerminErinnerungen(jetztInnerhalbDesBerliner_00_02_Uhr_Fensters);

        var gestern = await db.Termine.AsNoTracking().SingleAsync(t => t.Id == berlinGestern);
        var heute = await db.Termine.AsNoTracking().SingleAsync(t => t.Id == berlinHeute);
        Assert.That(gestern.ErinnerungVorTerminGesendetAm, Is.Null, "ein bereits vergangener Termin (Berlin-gestern) darf nicht ins Vorlauf-Fenster fallen");
        Assert.That(heute.ErinnerungVorTerminGesendetAm, Is.Not.Null);
    }
}
