using Fortissimo.Api.Benachrichtigungen;
using Fortissimo.Api.Mail;
using Fortissimo.Api.Push;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
// Namensalias noetig: "Fortissimo.Api.Tests" enthaelt selbst einen Unternamensraum "Mail"
// (Tests/Mail/MailVersandTests.cs), der beim unqualifizierten Zugriff ueberall unterhalb
// von Fortissimo.Api.Tests den gleichnamigen Typ verdeckt (CS0118, siehe Fakes.cs).
using MailNachricht = Fortissimo.Api.Mail.Mail;

namespace Fortissimo.Api.Tests.Benachrichtigungen;

// Portiert aus benachrichtigung.service.spec.ts. Anders als die TS-Fassung (Prisma
// komplett gemockt) laeuft das hier gegen eine echte Datenbank, mit MailFake/PushFake
// statt der echten Aussenwelt-Dienste (Projektkonvention, siehe TermineServiceTests /
// PushDienstTests) - die Fachregeln sind identisch, nur die Beobachtungsart aendert sich:
// statt Aufrufargumente eines Mocks zu pruefen, wird der DB-Endzustand gepr ft.
public class BenachrichtigungServiceTests
{
    private FortissimoDbContext db = null!;
    private int mitgliedsstatusId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("benachrichtigungen");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        mitgliedsstatusId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").FirstAsync()).Id;
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    private BenachrichtigungService Dienst(IMailVersand? mail = null, IPush? push = null) =>
        new(db, mail ?? new MailFake(), push ?? new PushFake(), TestKonfiguration.Mit(), NullLogger<BenachrichtigungService>.Instance);

    private async Task<int> NeuerUser(string email)
    {
        var u = new User { Email = email, PasswordHash = "x", Role = Role.MITGLIED };
        db.Users.Add(u);
        await db.SaveChangesAsync();
        return u.Id;
    }

    private async Task<int> NeuesMitglied(string nachname, string? email, bool benachrichtigungPerEmail = true, int? userId = null)
    {
        var m = new Mitglied
        {
            Vorname = "Max", Nachname = nachname, MitgliedsstatusId = mitgliedsstatusId,
            Email = email, BenachrichtigungPerEmail = benachrichtigungPerEmail, UserId = userId,
        };
        db.Mitglieder.Add(m);
        await db.SaveChangesAsync();
        return m.Id;
    }

    private async Task NeueErziehungsberechtigung(int kindId, int elternId)
    {
        db.Erziehungsberechtigungen.Add(new Erziehungsberechtigung { KindId = kindId, ErziehungsberechtigterId = elternId });
        await db.SaveChangesAsync();
    }

    private async Task NeuePushAbo(int userId, string endpoint)
    {
        db.PushAbos.Add(new PushAbo { UserId = userId, Endpoint = endpoint, P256dh = "k", Auth = "a" });
        await db.SaveChangesAsync();
    }

    private async Task<int> NeueNachricht(NachrichtKanal[] kanaele, int[] empfaengerMitgliedIds, int? erstelltVonUserId = null, string betreff = "Probe faellt aus", string text = "Bitte beachten.")
    {
        var n = new Nachricht { Betreff = betreff, Text = text, Kanaele = kanaele, ErstelltVonUserId = erstelltVonUserId };
        db.Nachrichten.Add(n);
        await db.SaveChangesAsync();
        foreach (var mitgliedId in empfaengerMitgliedIds)
            db.NachrichtEmpfaenger.Add(new NachrichtEmpfaenger { NachrichtId = n.Id, MitgliedId = mitgliedId });
        await db.SaveChangesAsync();
        return n.Id;
    }

    private Task<List<NachrichtZustellung>> Zustellungen(int nachrichtId) =>
        db.NachrichtZustellungen.AsNoTracking().Where(z => z.NachrichtId == nachrichtId).ToListAsync();

    // --- VersandLaeuft (reine Funktion) ---

    private static readonly DateTime Jetzt = new(2026, 8, 27, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    public void VersandLaeuft_gilt_als_nicht_laufend_wenn_nie_gestartet() =>
        Assert.That(BenachrichtigungService.VersandLaeuft(new Nachricht(), Jetzt), Is.False);

    [Test]
    public void VersandLaeuft_gilt_als_laufend_solange_kein_Ende_geschrieben_und_der_Start_frisch_ist() =>
        Assert.That(BenachrichtigungService.VersandLaeuft(
            new Nachricht { ZustellungGestartetAm = Jetzt.AddSeconds(-30) }, Jetzt), Is.True);

    [Test]
    public void VersandLaeuft_gilt_als_nicht_laufend_sobald_ein_Ende_geschrieben_ist() =>
        Assert.That(BenachrichtigungService.VersandLaeuft(
            new Nachricht { ZustellungGestartetAm = Jetzt.AddSeconds(-30), ZustellungBeendetAm = Jetzt }, Jetzt), Is.False);

    [Test]
    public void VersandLaeuft_gibt_einen_abgestuerzten_Versand_nach_der_Zeitgrenze_wieder_frei() =>
        Assert.That(BenachrichtigungService.VersandLaeuft(
            new Nachricht { ZustellungGestartetAm = Jetzt.AddMilliseconds(-BenachrichtigungService.VersandZeitgrenzeMs - 1) }, Jetzt), Is.False);

    // --- Zustellen: Empfaenger-Aufloesung und Zeilen ---

    [Test]
    public async Task Legt_fuer_jede_aufgeloeste_Adresse_eine_Zustellzeile_an()
    {
        var kindId = await NeuesMitglied("Kind", "kind@example.de");
        var elternId = await NeuesMitglied("Mutter", "mutter@example.de");
        await NeueErziehungsberechtigung(kindId, elternId);
        var nachrichtId = await NeueNachricht([NachrichtKanal.EMAIL], [kindId]);

        await Dienst().Zustellen(nachrichtId);

        var zeilen = await Zustellungen(nachrichtId);
        Assert.That(zeilen.Select(z => (z.MitgliedId, z.Adresse, z.Status)), Is.EquivalentTo(new[]
        {
            (kindId, "kind@example.de", ZustellStatus.GESENDET),
            (kindId, "mutter@example.de", ZustellStatus.GESENDET),
        }));
    }

    [Test]
    public async Task Legt_fuer_ein_Mitglied_ohne_Adresse_eine_Zeile_KEINE_ADRESSE_an_und_versucht_keinen_Versand()
    {
        var mitgliedId = await NeuesMitglied("Ohnemail", null);
        var nachrichtId = await NeueNachricht([NachrichtKanal.EMAIL], [mitgliedId]);
        var mail = new MailFake();

        await Dienst(mail).Zustellen(nachrichtId);

        var zeilen = await Zustellungen(nachrichtId);
        Assert.That(zeilen, Has.Count.EqualTo(1));
        Assert.That(zeilen[0].Status, Is.EqualTo(ZustellStatus.KEINE_ADRESSE));
        Assert.That(zeilen[0].Adresse, Is.Null);
        Assert.That(mail.Gesendet, Is.Empty);
    }

    [Test]
    public async Task Legt_keine_Zustellzeilen_an_wenn_EMail_nicht_gewaehlt_wurde()
    {
        var mitgliedId = await NeuesMitglied("A", "a@example.de");
        var nachrichtId = await NeueNachricht([NachrichtKanal.PUSH], [mitgliedId]);
        var mail = new MailFake();

        await Dienst(mail).Zustellen(nachrichtId);

        Assert.That(await Zustellungen(nachrichtId), Is.Empty);
        Assert.That(mail.Gesendet, Is.Empty);
    }

    [Test]
    public async Task Verschickt_an_jede_offene_Zeile_und_traegt_die_Absenderadresse_als_AntwortAn_ein()
    {
        var userId = await NeuerUser("vorstand@verein.de");
        var mitgliedId = await NeuesMitglied("Anna", "anna@example.de");
        var nachrichtId = await NeueNachricht([NachrichtKanal.EMAIL], [mitgliedId], erstelltVonUserId: userId);
        var mail = new MailFake();

        await Dienst(mail).Zustellen(nachrichtId);

        Assert.That(mail.Gesendet, Has.Count.EqualTo(1));
        var gesendet = mail.Gesendet[0];
        Assert.That(gesendet.An, Is.EqualTo("anna@example.de"));
        Assert.That(gesendet.Betreff, Is.EqualTo("Probe faellt aus"));
        Assert.That(gesendet.Text, Is.EqualTo("Bitte beachten."));
        Assert.That(gesendet.AntwortAn, Is.EqualTo("vorstand@verein.de"));
    }

    [Test]
    public async Task Setzt_kein_AntwortAn_wenn_die_Nachricht_automatisch_erzeugt_wurde()
    {
        var mitgliedId = await NeuesMitglied("Anna", "anna@example.de");
        var nachrichtId = await NeueNachricht([NachrichtKanal.EMAIL], [mitgliedId], erstelltVonUserId: null);
        var mail = new MailFake();

        await Dienst(mail).Zustellen(nachrichtId);

        Assert.That(mail.Gesendet[0].AntwortAn, Is.Null);
    }

    [Test]
    public async Task Laesst_einen_Einzelfehler_die_uebrigen_Zustellungen_nicht_stoppen()
    {
        var kaputtId = await NeuesMitglied("Kaputt", "kaputt@example.de");
        var annaId = await NeuesMitglied("Anna", "anna@example.de");
        var nachrichtId = await NeueNachricht([NachrichtKanal.EMAIL], [kaputtId, annaId]);
        var mail = new SelektivFehlerMailFake("kaputt@example.de", "550 unknown recipient");

        await Dienst(mail).Zustellen(nachrichtId);

        Assert.That(mail.Gesendet.Select(m => m.An), Is.EquivalentTo(new[] { "anna@example.de" }));
        var zeilen = await Zustellungen(nachrichtId);
        var kaputteZeile = zeilen.Single(z => z.MitgliedId == kaputtId);
        Assert.That(kaputteZeile.Status, Is.EqualTo(ZustellStatus.FEHLGESCHLAGEN));
        Assert.That(kaputteZeile.Fehlertext, Is.EqualTo("550 unknown recipient"));
        var gutgegangeneZeile = zeilen.Single(z => z.MitgliedId == annaId);
        Assert.That(gutgegangeneZeile.Status, Is.EqualTo(ZustellStatus.GESENDET));
        Assert.That(gutgegangeneZeile.Fehlertext, Is.Null);

        // Das Ende des Versands wird auch dann geschrieben, wenn eine Zeile
        // dazwischen scheitert (finally-Garantie, siehe "unerwartet abbricht" in der
        // TS-Vorlage - dort war die Ursache ein Absturz von findMany selbst, hier eine
        // scheiternde Einzelzustellung; beide Wege muessen im finally landen).
        var nachricht = await db.Nachrichten.AsNoTracking().SingleAsync(n => n.Id == nachrichtId);
        Assert.That(nachricht.ZustellungBeendetAm, Is.Not.Null);
    }

    [Test]
    public async Task Legt_keine_zweiten_Zeilen_an_wenn_schon_welche_existieren()
    {
        var mitgliedId = await NeuesMitglied("Anna", "anna@example.de");
        var nachrichtId = await NeueNachricht([NachrichtKanal.EMAIL], [mitgliedId]);
        var mail = new MailFake();
        var dienst = Dienst(mail);

        await dienst.Zustellen(nachrichtId);
        await dienst.Zustellen(nachrichtId);

        Assert.That(await Zustellungen(nachrichtId), Has.Count.EqualTo(1));
        Assert.That(mail.Gesendet, Has.Count.EqualTo(1), "die zweite Zustellung darf die Mail nicht erneut verschicken");
    }

    [Test]
    public async Task Schreibt_Start_und_Ende_des_Versands()
    {
        var mitgliedId = await NeuesMitglied("Anna", "anna@example.de");
        var nachrichtId = await NeueNachricht([NachrichtKanal.EMAIL], [mitgliedId]);

        await Dienst().Zustellen(nachrichtId);

        var nachricht = await db.Nachrichten.AsNoTracking().SingleAsync(n => n.Id == nachrichtId);
        Assert.That(nachricht.ZustellungGestartetAm, Is.Not.Null);
        Assert.That(nachricht.ZustellungBeendetAm, Is.Not.Null);
    }

    [Test]
    public async Task Bricht_still_ab_wenn_es_die_Nachricht_nicht_gibt()
    {
        var mail = new MailFake();
        Assert.DoesNotThrowAsync(() => Dienst(mail).Zustellen(999999));
        Assert.That(mail.Gesendet, Is.Empty);
    }

    // --- Push ---

    [Test]
    public async Task Stupst_jedes_Mitglied_mit_Benutzerkonto_an_aber_nur_mit_dem_Betreff()
    {
        var userId = await NeuerUser("anna@example.de");
        var mitgliedId = await NeuesMitglied("Anna", "anna@example.de", userId: userId);
        var nachrichtId = await NeueNachricht([NachrichtKanal.PUSH, NachrichtKanal.EMAIL], [mitgliedId]);
        var push = new PushFake();

        await Dienst(push: push).Zustellen(nachrichtId);

        Assert.That(push.Gesendet, Has.Count.EqualTo(1));
        var (angeschriebenerUser, meldung) = push.Gesendet[0];
        Assert.That(angeschriebenerUser, Is.EqualTo(userId));
        Assert.That(meldung.Text, Is.EqualTo("Probe faellt aus"));
        // Der Nachrichtentext bleibt im Postfach.
        Assert.That(meldung.Text, Does.Not.Contain("Bitte beachten."));
        Assert.That(meldung.Ziel, Is.EqualTo("/mein/nachrichten"));
    }

    [Test]
    public async Task Stupst_ein_Mitglied_ohne_Benutzerkonto_nicht_an()
    {
        var mitgliedId = await NeuesMitglied("Anna", "a@b.de", userId: null);
        var nachrichtId = await NeueNachricht([NachrichtKanal.PUSH, NachrichtKanal.EMAIL], [mitgliedId]);
        var push = new PushFake();

        await Dienst(push: push).Zustellen(nachrichtId);

        Assert.That(push.Gesendet, Is.Empty);
    }

    [Test]
    public async Task Stupst_auch_dann_an_wenn_kein_EMail_Kanal_gewaehlt_wurde()
    {
        var userId = await NeuerUser("anna@example.de");
        var mitgliedId = await NeuesMitglied("Anna", "anna@example.de", userId: userId);
        var nachrichtId = await NeueNachricht([NachrichtKanal.PUSH], [mitgliedId]);
        var push = new PushFake();
        var mail = new MailFake();

        await Dienst(mail, push).Zustellen(nachrichtId);

        Assert.That(push.Gesendet, Has.Count.EqualTo(1));
        Assert.That(mail.Gesendet, Is.Empty);
    }

    [Test]
    public async Task Laesst_einen_PushFehler_den_EMailVersand_nicht_aufhalten()
    {
        var userId = await NeuerUser("anna@example.de");
        var mitgliedId = await NeuesMitglied("Anna", "anna@example.de", userId: userId);
        var nachrichtId = await NeueNachricht([NachrichtKanal.PUSH, NachrichtKanal.EMAIL], [mitgliedId]);
        var mail = new MailFake();

        await Dienst(mail, new WerfenderPushFake()).Zustellen(nachrichtId);

        Assert.That(mail.Gesendet, Has.Count.EqualTo(1));
    }

    // --- Einstellung "keine E-Mail" ---

    [Test]
    public async Task Laesst_die_EMail_weg_wenn_abgewaehlt_und_ein_Geraet_angemeldet_ist()
    {
        var userId = await NeuerUser("anna@example.de");
        await NeuePushAbo(userId, "https://push.example/1");
        var mitgliedId = await NeuesMitglied("Anna", "anna@example.de", benachrichtigungPerEmail: false, userId: userId);
        var nachrichtId = await NeueNachricht([NachrichtKanal.EMAIL], [mitgliedId]);

        await Dienst().Zustellen(nachrichtId);

        Assert.That(await Zustellungen(nachrichtId), Is.Empty);
    }

    [Test]
    public async Task Schickt_trotzdem_EMail_wenn_abgewaehlt_aber_kein_Geraet_angemeldet_ist()
    {
        // Der Kern der Zusage "niemand faellt hinten runter": Wer sein letztes Geraet
        // abmeldet, bekommt von selbst wieder Post.
        var userId = await NeuerUser("anna@example.de");
        var mitgliedId = await NeuesMitglied("Anna", "anna@example.de", benachrichtigungPerEmail: false, userId: userId);
        var nachrichtId = await NeueNachricht([NachrichtKanal.EMAIL], [mitgliedId]);

        await Dienst().Zustellen(nachrichtId);

        var zeilen = await Zustellungen(nachrichtId);
        Assert.That(zeilen, Has.Count.EqualTo(1));
        Assert.That(zeilen[0].Adresse, Is.EqualTo("anna@example.de"));
    }

    [Test]
    public async Task Schickt_trotzdem_EMail_wenn_ein_Konto_ganz_fehlt()
    {
        var mitgliedId = await NeuesMitglied("Anna", "anna@example.de", benachrichtigungPerEmail: false, userId: null);
        var nachrichtId = await NeueNachricht([NachrichtKanal.EMAIL], [mitgliedId]);

        await Dienst().Zustellen(nachrichtId);

        Assert.That(await Zustellungen(nachrichtId), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Bedient_die_Erziehungsberechtigten_weiter_sie_haben_kein_eigenes_Push()
    {
        var userId = await NeuerUser("kind-konto@example.de");
        await NeuePushAbo(userId, "https://push.example/2");
        var kindId = await NeuesMitglied("Kind", "kind@example.de", benachrichtigungPerEmail: false, userId: userId);
        var elternId = await NeuesMitglied("Mutter", "mutter@example.de");
        await NeueErziehungsberechtigung(kindId, elternId);
        var nachrichtId = await NeueNachricht([NachrichtKanal.EMAIL], [kindId]);

        await Dienst().Zustellen(nachrichtId);

        var zeilen = await Zustellungen(nachrichtId);
        Assert.That(zeilen, Has.Count.EqualTo(1));
        Assert.That(zeilen[0].Adresse, Is.EqualTo("mutter@example.de"));
    }

    // --- Wiederhole ---

    [Test]
    public async Task Setzt_bei_der_Wiederholung_nur_fehlgeschlagene_Zeilen_zurueck()
    {
        var offenBleibtId = await NeuesMitglied("KeineAdresse", null);
        var wirdWiederholtId = await NeuesMitglied("Anna", "anna@example.de");
        var nachrichtId = await NeueNachricht([NachrichtKanal.EMAIL], [offenBleibtId, wirdWiederholtId]);

        // Erster Lauf: eine Zeile bleibt KEINE_ADRESSE, die andere schlaegt fehl.
        await Dienst(new SelektivFehlerMailFake("anna@example.de", "SMTP weg")).Zustellen(nachrichtId);
        var nachErstemLauf = await Zustellungen(nachrichtId);
        Assert.That(nachErstemLauf.Single(z => z.MitgliedId == offenBleibtId).Status, Is.EqualTo(ZustellStatus.KEINE_ADRESSE));
        Assert.That(nachErstemLauf.Single(z => z.MitgliedId == wirdWiederholtId).Status, Is.EqualTo(ZustellStatus.FEHLGESCHLAGEN));

        var mail = new MailFake();
        await Dienst(mail).Wiederhole(nachrichtId);

        var zeilen = await Zustellungen(nachrichtId);
        Assert.That(zeilen.Single(z => z.MitgliedId == offenBleibtId).Status, Is.EqualTo(ZustellStatus.KEINE_ADRESSE), "KEINE_ADRESSE aendert eine Wiederholung nicht");
        Assert.That(zeilen.Single(z => z.MitgliedId == wirdWiederholtId).Status, Is.EqualTo(ZustellStatus.GESENDET));
        Assert.That(mail.Gesendet.Select(m => m.An), Is.EquivalentTo(new[] { "anna@example.de" }));
    }

    private sealed class SelektivFehlerMailFake(string fehlerAdresse, string fehlermeldung = "Fehler") : IMailVersand
    {
        public List<MailNachricht> Gesendet { get; } = [];
        public Task Sende(MailNachricht mail)
        {
            if (mail.An == fehlerAdresse) throw new InvalidOperationException(fehlermeldung);
            Gesendet.Add(mail);
            return Task.CompletedTask;
        }
        public Task SendePasswortReset(string empfaenger, string link) => Task.CompletedTask;
    }

    private sealed class WerfenderPushFake : IPush
    {
        public bool IstAktiv => true;
        public string? OeffentlicherSchluessel => null;
        public Task Abonniere(int userId, PushAboDaten abo) => Task.CompletedTask;
        public Task Kuendige(int userId, string endpoint) => Task.CompletedTask;
        public Task<int> SendeAn(int userId, PushMeldung meldung) => throw new InvalidOperationException("Push-Dienst weg");
    }
}
