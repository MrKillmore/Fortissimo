using Fortissimo.Api.Erinnerungen;
using Fortissimo.Api.Mail;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MailNachricht = Fortissimo.Api.Mail.Mail;

namespace Fortissimo.Api.Tests.Erinnerungen;

// Die Geburtstagsmail an die Verwaltung (Nutzerauftrag vom 2026-10-15): nur an Verwalter,
// nie an das Geburtstagskind selbst, ohne Verwalter an den Administrator, nur aktive Spieler.
public class GeburtstagsServiceTests
{
    /// Nimmt entgegen, was verschickt wuerde; eine Adresse kann gezielt scheitern.
    private sealed class MailSpion : IMailVersand
    {
        public List<MailNachricht> Gesendet { get; } = [];
        public string? ScheitertAn { get; set; }

        public Task Sende(MailNachricht mail)
        {
            if (mail.An == ScheitertAn) throw new InvalidOperationException("SMTP tot");
            Gesendet.Add(mail);
            return Task.CompletedTask;
        }

        public Task SendePasswortReset(string empfaenger, string resetLink) => Task.CompletedTask;
    }

    /// 15.10.2026, 07:00 Berliner Zeit.
    private static readonly DateTime Jetzt = new(2026, 10, 15, 5, 0, 0, DateTimeKind.Utc);

    private FortissimoDbContext db = null!;
    private GeburtstagsService service = null!;
    private MailSpion mail = null!;
    private int aktivId, passivId, ausgetretenId;
    private int seedAdminId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("geburtstage");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        var status = await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").ToListAsync();
        aktivId = status.Single(w => w.Wert == "aktiv").Id;
        passivId = status.Single(w => w.Wert == "passiv").Id;
        ausgetretenId = status.Single(w => w.Wert == "ausgetreten").Id;
        seedAdminId = (await db.Users.SingleAsync()).Id;

        mail = new MailSpion();
        service = new GeburtstagsService(db, mail,
            TestKonfiguration.Mit(("VEREINSNAME", "Testverein"), ("APP_BASIS_URL", "https://test.local")),
            NullLogger<GeburtstagsService>.Instance);
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    private async Task<User> NeuesKonto(string email, Role rolle, bool aktiv = true)
    {
        var u = new User { Email = email, PasswordHash = "x", Role = rolle, Aktiv = aktiv };
        db.Users.Add(u);
        await db.SaveChangesAsync();
        return u;
    }

    private async Task<Mitglied> NeuesMitglied(string vorname, DateTime? geburtsdatum, int? statusId = null, int? userId = null)
    {
        var m = new Mitglied
        {
            Vorname = vorname, Nachname = "Muster", MitgliedsstatusId = statusId ?? aktivId, UserId = userId,
            Geburtsdatum = geburtsdatum is { } g ? DateTime.SpecifyKind(g, DateTimeKind.Utc) : null,
        };
        db.Mitglieder.Add(m);
        await db.SaveChangesAsync();
        return m;
    }

    private static DateTime Geboren(int jahr, int monat = 10, int tag = 15) => new(jahr, monat, tag);

    [Test]
    public async Task Ein_Geburtstagskind_wird_der_Verwaltung_gemeldet_und_nicht_dem_Administrator()
    {
        await NeuesKonto("verwaltung@test.local", Role.VERWALTUNG);
        var kind = await NeuesMitglied("Anna", Geboren(1986));

        var ergebnis = await service.Versende(Jetzt);

        var gesendet = mail.Gesendet.Single();
        Assert.Multiple(() =>
        {
            Assert.That(gesendet.An, Is.EqualTo("verwaltung@test.local"), "nur die Verwaltung, der Administrator nicht");
            Assert.That(gesendet.Betreff, Is.EqualTo("Geburtstag heute: Anna Muster (40)"));
            Assert.That(gesendet.Text, Does.Contain("Anna Muster — wird 40"));
            Assert.That(gesendet.Text, Does.Contain($"https://test.local/mitglieder/{kind.Id}/bearbeiten"));
            Assert.That(gesendet.Text, Does.Contain("15.10.2026"));
            Assert.That(ergebnis, Is.EqualTo(new GeburtstagsErgebnis(1, 1, 0)));
        });
    }

    /// **Der Kern der Vorgabe:** Der Verwalter, der selbst Geburtstag hat, erfährt nichts
    /// davon - die anderen schon.
    ///
    /// SABOTAGE: In `Versende` den Filter `k.UserId != userId` entfernen - dann bekommt auch
    /// das Geburtstagskind die Mail, und die erste Prüfung wird rot.
    [Test]
    public async Task Der_Verwalter_mit_Geburtstag_bekommt_keine_Mail_der_andere_schon()
    {
        var selbst = await NeuesKonto("selbst@test.local", Role.VERWALTUNG);
        await NeuesKonto("andere@test.local", Role.VERWALTUNG);
        await NeuesMitglied("Bernd", Geboren(1970), userId: selbst.Id);

        await service.Versende(Jetzt);

        Assert.That(mail.Gesendet.Select(m => m.An), Is.EqualTo(new[] { "andere@test.local" }));
    }

    /// Haben zwei Geburtstag und einer davon ist Verwalter, bekommt er die Mail - aber nur
    /// mit dem anderen darin.
    [Test]
    public async Task Der_Verwalter_sieht_die_anderen_Geburtstagskinder_aber_nicht_sich_selbst()
    {
        var selbst = await NeuesKonto("selbst@test.local", Role.VERWALTUNG);
        await NeuesMitglied("Bernd", Geboren(1970), userId: selbst.Id);
        await NeuesMitglied("Clara", Geboren(2000));

        await service.Versende(Jetzt);

        var gesendet = mail.Gesendet.Single();
        Assert.Multiple(() =>
        {
            Assert.That(gesendet.Text, Does.Contain("Clara Muster"));
            Assert.That(gesendet.Text, Does.Not.Contain("Bernd"));
            Assert.That(gesendet.Betreff, Does.Contain("Clara"));
        });
    }

    /// Ohne aktives Verwaltungskonto geht die Mail an die Administratoren. Ein
    /// deaktivierter Verwalter zählt nicht als vorhanden.
    [Test]
    public async Task Ohne_aktiven_Verwalter_bekommt_der_Administrator_die_Mail()
    {
        await NeuesKonto("weg@test.local", Role.VERWALTUNG, aktiv: false);
        await NeuesMitglied("Anna", Geboren(1986));

        await service.Versende(Jetzt);

        var adminEmail = (await db.Users.SingleAsync(u => u.Id == seedAdminId)).Email;
        Assert.That(mail.Gesendet.Select(m => m.An), Is.EqualTo(new[] { adminEmail }));
    }

    /// Auch im Ersatzweg gilt: Der Administrator mit Geburtstag erfährt es nicht.
    [Test]
    public async Task Auch_der_Administrator_bekommt_seinen_eigenen_Geburtstag_nicht_gemeldet()
    {
        await NeuesMitglied("Admin", Geboren(1960), userId: seedAdminId);

        var ergebnis = await service.Versende(Jetzt);

        Assert.Multiple(() =>
        {
            Assert.That(mail.Gesendet, Is.Empty);
            Assert.That(ergebnis, Is.EqualTo(new GeburtstagsErgebnis(1, 0, 0)));
        });
    }

    /// Nur aktive Spieler (Nachtrag des Nutzers vom selben Tag): Passive und Ausgetretene
    /// bleiben draußen, ebenso wer an einem anderen Tag oder ohne Datum erfasst ist.
    [Test]
    public async Task Nur_aktive_Spieler_mit_Geburtstag_heute_zaehlen()
    {
        await NeuesKonto("verwaltung@test.local", Role.VERWALTUNG);
        await NeuesMitglied("Passiv", Geboren(1980), statusId: passivId);
        await NeuesMitglied("Ausgetreten", Geboren(1980), statusId: ausgetretenId);
        await NeuesMitglied("Morgen", Geboren(1980, 10, 16));
        await NeuesMitglied("Ohne", null);

        var ergebnis = await service.Versende(Jetzt);

        Assert.Multiple(() =>
        {
            Assert.That(mail.Gesendet, Is.Empty);
            Assert.That(ergebnis, Is.EqualTo(new GeburtstagsErgebnis(0, 0, 0)));
        });
    }

    /// "Heute" ist der Berliner Kalendertag: Um 23:30 UTC am 14.10. ist in Berlin schon der 15.
    [Test]
    public async Task Heute_ist_der_Berliner_Kalendertag()
    {
        await NeuesKonto("verwaltung@test.local", Role.VERWALTUNG);
        await NeuesMitglied("Anna", Geboren(1986));

        await service.Versende(new DateTime(2026, 10, 14, 23, 30, 0, DateTimeKind.Utc));

        Assert.That(mail.Gesendet, Has.Count.EqualTo(1));
    }

    /// Mehrere Geburtstagskinder stehen in EINER Mail, nicht in je einer.
    [Test]
    public async Task Mehrere_Geburtstagskinder_stehen_in_einer_Mail()
    {
        await NeuesKonto("verwaltung@test.local", Role.VERWALTUNG);
        await NeuesMitglied("Anna", Geboren(1986));
        await NeuesMitglied("Clara", Geboren(2000));

        await service.Versende(Jetzt);

        var gesendet = mail.Gesendet.Single();
        Assert.Multiple(() =>
        {
            Assert.That(gesendet.Betreff, Is.EqualTo("2 Geburtstage heute"));
            Assert.That(gesendet.Text, Does.Contain("Anna Muster — wird 40"));
            Assert.That(gesendet.Text, Does.Contain("Clara Muster — wird 26"));
        });
    }

    /// Eine kaputte Adresse bringt die anderen Empfänger nicht um ihre Mail.
    [Test]
    public async Task Ein_Mailfehler_haelt_die_uebrigen_Empfaenger_nicht_auf()
    {
        await NeuesKonto("kaputt@test.local", Role.VERWALTUNG);
        await NeuesKonto("heil@test.local", Role.VERWALTUNG);
        await NeuesMitglied("Anna", Geboren(1986));
        mail.ScheitertAn = "kaputt@test.local";

        var ergebnis = await service.Versende(Jetzt);

        Assert.Multiple(() =>
        {
            Assert.That(mail.Gesendet.Select(m => m.An), Is.EqualTo(new[] { "heil@test.local" }));
            Assert.That(ergebnis, Is.EqualTo(new GeburtstagsErgebnis(1, 1, 1)));
        });
    }

    [TestCase(2027, 2, 28, true, TestName = "29. Februar wird im Nichtschaltjahr am 28. gemeldet")]
    [TestCase(2028, 2, 28, false, TestName = "29. Februar wird im Schaltjahr nicht am 28. gemeldet")]
    [TestCase(2028, 2, 29, true, TestName = "29. Februar wird im Schaltjahr am 29. gemeldet")]
    [TestCase(2027, 3, 1, false, TestName = "29. Februar wird im Nichtschaltjahr nicht am 1. März gemeldet")]
    public void Schalttagskinder(int jahr, int monat, int tag, bool erwartet) =>
        Assert.That(GeburtstagsService.HatGeburtstag(new DateTime(2000, 2, 29), new DateTime(jahr, monat, tag)), Is.EqualTo(erwartet));
}
