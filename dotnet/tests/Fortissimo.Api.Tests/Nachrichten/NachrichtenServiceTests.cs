using Fortissimo.Api.Benachrichtigungen;
using Fortissimo.Api.Common;
using Fortissimo.Api.Mail;
using Fortissimo.Api.Nachrichten;
using Fortissimo.Api.Push;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Nachrichten;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fortissimo.Api.Tests.Nachrichten;

// Portiert aus nachrichten.service.spec.ts. Anders als die TS-Fassung (Repository und
// Zustellschicht komplett gemockt) laeuft das hier gegen eine echte Datenbank mit
// MailFake/PushFake statt der echten Aussenwelt-Dienste (Projektkonvention, siehe
// BenachrichtigungServiceTests) - die Fachregeln sind identisch, nur die Beobachtungsart
// aendert sich: statt Aufrufargumente eines Mocks zu pruefen, wird der DB-Endzustand bzw.
// das Protokoll geprueft. `Zustellen`/`Wiederhole` laufen bewusst ohne await in einem
// eigenen Scope (siehe NachrichtenService-Klassenkommentar) - Tests dafuer pollen statt
// eine feste Zeit zu schlafen (gleiches Muster wie AuthControllerTests.WartetAufResetLink).
public class NachrichtenServiceTests
{
    private ServiceProvider sp = null!;
    private FortissimoDbContext db = null!;
    private NachrichtenService service = null!;
    private ProtokollFake protokoll = null!;
    private MailFake mail = null!;
    private int mitgliedsstatusId;
    private int adminUserId;

    private async Task Setup(string praefix, bool benachrichtigungWirft = false)
    {
        mail = new MailFake();
        var services = new ServiceCollection()
            .AddFortissimoDbContext(await Datenbanken.NeuLeer(praefix))
            .MitEntschaerfterEfWarnung();
        services.AddSingleton<IMailVersand>(mail);
        services.AddSingleton<IPush>(new PushFake());
        services.AddSingleton(TestKonfiguration.Mit());
        services.AddSingleton<Microsoft.Extensions.Logging.ILogger<BenachrichtigungService>>(NullLogger<BenachrichtigungService>.Instance);
        if (benachrichtigungWirft)
            services.AddScoped<BenachrichtigungService>(_ => throw new InvalidOperationException("SMTP nicht erreichbar"));
        else
            services.AddScoped<BenachrichtigungService>();
        services.AddScoped<NachrichtenRepository>();

        sp = services.BuildServiceProvider();
        db = sp.GetRequiredService<FortissimoDbContext>();
        await db.Database.MigrateAsync();
        await Seed.Ausfuehren(db, "admin@test.local", "change-me-please", CancellationToken.None);
        mitgliedsstatusId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").FirstAsync()).Id;
        adminUserId = (await db.Users.SingleAsync(u => u.Email == "admin@test.local")).Id;

        protokoll = new ProtokollFake();
        service = new NachrichtenService(sp.GetRequiredService<NachrichtenRepository>(), protokoll, sp.GetRequiredService<IServiceScopeFactory>(), NullLogger<NachrichtenService>.Instance);
    }

    [TearDown]
    public async Task Teardown()
    {
        db.Dispose();
        await sp.DisposeAsync();
    }

    private async Task<int> NeuesMitglied(string nachname, string? email = "empfaenger@example.org")
    {
        var m = new Mitglied { Vorname = "Max", Nachname = nachname, MitgliedsstatusId = mitgliedsstatusId, Email = email, BenachrichtigungPerEmail = true };
        db.Mitglieder.Add(m);
        await db.SaveChangesAsync();
        return m.Id;
    }

    private static async Task Wartet(Func<bool> bedingung, string beschreibung, int fristMs = 2000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(fristMs);
        while (!bedingung())
        {
            if (DateTime.UtcNow > deadline) Assert.Fail($"Bedingung nicht innerhalb von {fristMs}ms erfuellt: {beschreibung}");
            await Task.Delay(25);
        }
    }

    // --- FindAll / FindById ---

    [Test]
    public async Task Listet_alle_Nachrichten()
    {
        await Setup("nachrichten-findall");
        var mitgliedId = await NeuesMitglied("Findall");
        await service.Create(new CreateNachrichtDto { Betreff = "B1", Text = "T1", Kanaele = [NachrichtKanal.PUSH], EmpfaengerMitgliedIds = [mitgliedId] }, adminUserId);
        await service.Create(new CreateNachrichtDto { Betreff = "B2", Text = "T2", Kanaele = [NachrichtKanal.PUSH], EmpfaengerMitgliedIds = [mitgliedId] }, adminUserId);

        var alle = await service.FindAll();

        Assert.That(alle, Has.Count.EqualTo(2));
        Assert.That(alle[0].Betreff, Is.EqualTo("B2"), "neueste zuerst");
    }

    [Test]
    public async Task Wirft_404_bei_unbekannter_Nachricht()
    {
        await Setup("nachrichten-404");
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.FindById(99999))!;
        Assert.That(fehler.StatusCode, Is.EqualTo(404));
    }

    // --- Create ---

    [Test]
    public async Task Erstellt_Nachricht_mit_Absender_und_Empfaengern()
    {
        await Setup("nachrichten-create");
        var m1 = await NeuesMitglied("Eins");
        var m2 = await NeuesMitglied("Zwei");

        var dto = new CreateNachrichtDto { Betreff = " Probe fällt aus ", Text = " Bitte beachten. ", Kanaele = [NachrichtKanal.PUSH, NachrichtKanal.EMAIL], EmpfaengerMitgliedIds = [m1, m2] };
        var ergebnis = await service.Create(dto, adminUserId);

        Assert.That(ergebnis.Betreff, Is.EqualTo("Probe fällt aus"), "wird getrimmt");
        Assert.That(ergebnis.Text, Is.EqualTo("Bitte beachten."));
        Assert.That(ergebnis.Kanaele, Is.EquivalentTo(new[] { NachrichtKanal.PUSH, NachrichtKanal.EMAIL }));
        Assert.That(ergebnis.ErstelltVonUserId, Is.EqualTo(adminUserId));
        Assert.That(ergebnis.Empfaenger.Select(e => e.MitgliedId), Is.EquivalentTo(new[] { m1, m2 }));

        var gespeichert = await db.Nachrichten.AsNoTracking().Include(n => n.NachrichtEmpfaenger).SingleAsync(n => n.Id == ergebnis.Id);
        Assert.That(gespeichert.NachrichtEmpfaenger.Select(e => e.MitgliedId), Is.EquivalentTo(new[] { m1, m2 }));
    }

    [Test]
    public async Task Stoesst_den_Versand_an_ohne_auf_ihn_zu_warten()
    {
        await Setup("nachrichten-versand");
        var mitgliedId = await NeuesMitglied("Versand");

        var ergebnis = await service.Create(
            new CreateNachrichtDto { Betreff = "B", Text = "T", Kanaele = [NachrichtKanal.EMAIL], EmpfaengerMitgliedIds = [mitgliedId] }, adminUserId);

        // Die Ruckgabe steht sofort - der Versand danach, im Hintergrund.
        Assert.That(ergebnis.Id, Is.GreaterThan(0));
        await Wartet(() => mail.Gesendet.Count == 1, "Mail wurde verschickt");
        Assert.That(mail.Gesendet[0].An, Is.EqualTo("empfaenger@example.org"));
    }

    [Test]
    public async Task Gibt_die_Nachricht_auch_dann_zurueck_wenn_die_Zustellung_sofort_scheitert()
    {
        await Setup("nachrichten-versand-fehler", benachrichtigungWirft: true);
        var mitgliedId = await NeuesMitglied("Fehler");

        var ergebnis = await service.Create(
            new CreateNachrichtDto { Betreff = "B", Text = "T", Kanaele = [NachrichtKanal.EMAIL], EmpfaengerMitgliedIds = [mitgliedId] }, adminUserId);

        Assert.That(ergebnis.Id, Is.GreaterThan(0));
        await Wartet(() => protokoll.Fehler.Count == 1, "Fehlschlag wurde protokolliert");
        Assert.That(protokoll.Fehler[0].Bereich, Is.EqualTo(ProtokollBereich.NACHRICHTEN));
        Assert.That(protokoll.Fehler[0].Text, Does.Contain($"Zustellung der Nachricht {ergebnis.Id} abgebrochen"));
    }

    // --- ErneutSenden ---

    [Test]
    public async Task Wiederholt_den_Versand_einer_abgeschlossenen_Nachricht()
    {
        await Setup("nachrichten-wiederholen");
        var mitgliedId = await NeuesMitglied("Wiederholen");
        var n = new Nachricht
        {
            Betreff = "B", Text = "T", Kanaele = [NachrichtKanal.EMAIL],
            ZustellungGestartetAm = new DateTime(2026, 8, 27, 10, 0, 0, DateTimeKind.Utc),
            ZustellungBeendetAm = new DateTime(2026, 8, 27, 10, 0, 5, DateTimeKind.Utc),
        };
        db.Nachrichten.Add(n);
        await db.SaveChangesAsync();
        db.NachrichtEmpfaenger.Add(new NachrichtEmpfaenger { NachrichtId = n.Id, MitgliedId = mitgliedId });
        db.NachrichtZustellungen.Add(new NachrichtZustellung { NachrichtId = n.Id, MitgliedId = mitgliedId, Kanal = NachrichtKanal.EMAIL, Adresse = "empfaenger@example.org", Status = ZustellStatus.FEHLGESCHLAGEN, Fehlertext = "zuvor gescheitert" });
        await db.SaveChangesAsync();

        await service.ErneutSenden(n.Id);

        await Wartet(() => mail.Gesendet.Count == 1, "Mail wurde erneut verschickt");
        var zustellung = await db.NachrichtZustellungen.AsNoTracking().SingleAsync(z => z.NachrichtId == n.Id);
        Assert.That(zustellung.Status, Is.EqualTo(ZustellStatus.GESENDET));
    }

    /// Empfaengerliste und Zustellprotokoll gehen mit der Nachricht - und zwar in der
    /// DATENBANK, nicht nur in `NachrichtenRepository.LoescheAelterAls`.
    ///
    /// Bis v3.1.29 standen beide Fremdschluessel auf Restrict, und die Aufraeumarbeit
    /// stand in jener einen Methode. Jeder andere Weg zu einer Nachricht - ein zweites
    /// Programm, ein Wartungsskript, `psql` - waere entweder am Fremdschluessel
    /// gescheitert oder haette die Regel neu erfinden muessen (Befund D-1).
    ///
    /// Rohes SQL, nicht EF: EF wuerde die Regel selbst anwenden und damit verdecken, was
    /// die Datenbank tut.
    [Test]
    public async Task Ein_Loeschen_am_Dienst_vorbei_nimmt_Empfaenger_und_Zustellungen_mit()
    {
        await Setup("nachrichten-kaskade");
        var mitgliedId = await NeuesMitglied("Kaskade");
        var n = new Nachricht { Betreff = "B", Text = "T", Kanaele = [NachrichtKanal.EMAIL] };
        db.Nachrichten.Add(n);
        await db.SaveChangesAsync();
        db.NachrichtEmpfaenger.Add(new NachrichtEmpfaenger { NachrichtId = n.Id, MitgliedId = mitgliedId });
        db.NachrichtZustellungen.Add(new NachrichtZustellung { NachrichtId = n.Id, MitgliedId = mitgliedId, Kanal = NachrichtKanal.EMAIL, Adresse = "empfaenger@example.org", Status = ZustellStatus.GESENDET });
        await db.SaveChangesAsync();

        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"Nachricht\" WHERE id = {n.Id}");

        Assert.Multiple(async () =>
        {
            Assert.That(await db.NachrichtEmpfaenger.CountAsync(e => e.NachrichtId == n.Id), Is.EqualTo(0));
            Assert.That(await db.NachrichtZustellungen.CountAsync(z => z.NachrichtId == n.Id), Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Verweigert_die_Wiederholung_solange_ein_Versand_laeuft()
    {
        await Setup("nachrichten-wiederholen-laeuft");
        var n = new Nachricht { Betreff = "B", Text = "T", Kanaele = [NachrichtKanal.EMAIL], ZustellungGestartetAm = DateTime.UtcNow, ZustellungBeendetAm = null };
        db.Nachrichten.Add(n);
        await db.SaveChangesAsync();

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.ErneutSenden(n.Id))!;
        Assert.That(fehler.StatusCode, Is.EqualTo(409));
        Assert.That(mail.Gesendet, Is.Empty);
    }

    [Test]
    public async Task Meldet_eine_unbekannte_Nachricht_beim_Wiederholen_als_nicht_gefunden()
    {
        await Setup("nachrichten-wiederholen-404");
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.ErneutSenden(99999))!;
        Assert.That(fehler.StatusCode, Is.EqualTo(404));
    }

    // --- Bereinigung ---

    [Test]
    public async Task Bereinigt_loescht_alles_vor_dem_Stichtag_und_meldet_die_Zahl()
    {
        await Setup("nachrichten-bereinigen");
        var mitgliedId = await NeuesMitglied("Alt");

        var alt = new Nachricht { Betreff = "Alt", Text = "T", Kanaele = [NachrichtKanal.EMAIL], CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        var neu = new Nachricht { Betreff = "Neu", Text = "T", Kanaele = [NachrichtKanal.EMAIL], CreatedAt = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc) };
        db.Nachrichten.AddRange(alt, neu);
        await db.SaveChangesAsync();
        db.NachrichtEmpfaenger.Add(new NachrichtEmpfaenger { NachrichtId = alt.Id, MitgliedId = mitgliedId });
        db.NachrichtZustellungen.Add(new NachrichtZustellung { NachrichtId = alt.Id, MitgliedId = mitgliedId, Kanal = NachrichtKanal.EMAIL, Adresse = "x@example.org", Status = ZustellStatus.GESENDET });
        await db.SaveChangesAsync();

        var ergebnis = await service.Bereinige(new DateTime(2026, 9, 9, 12, 0, 0, DateTimeKind.Utc));

        Assert.That(ergebnis.Geloescht, Is.EqualTo(1));
        Assert.That(await db.Nachrichten.CountAsync(), Is.EqualTo(1));
        Assert.That((await db.Nachrichten.SingleAsync()).Betreff, Is.EqualTo("Neu"));
        Assert.That(await db.NachrichtEmpfaenger.CountAsync(), Is.EqualTo(0));
        Assert.That(await db.NachrichtZustellungen.CountAsync(), Is.EqualTo(0));
    }
}
