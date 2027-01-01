using Fortissimo.Api.Auth;
using Fortissimo.Api.Common;
using Fortissimo.Api.Mail;
using Fortissimo.Api.Users;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Users;
using Microsoft.EntityFrameworkCore;
using Fortissimo.Api.Tests.Infrastruktur;

namespace Fortissimo.Api.Tests.Users;

public class UsersServiceTests
{
    private FortissimoDbContext db = null!;
    private UsersService service = null!;
    private int adminId, zweiterAdminId, mitgliedUserId, mitgliedId;

    private Testdatenbank datenbank = null!;

    /// Nimmt entgegen, was tatsaechlich verschickt wuerde. Die Einladung geht als
    /// gewoehnliche `Mail` durch `Sende` - nicht ueber `SendePasswortReset`, das ist
    /// Absicht (siehe Einladung.cs).
    private sealed class MailFake : IMailVersand
    {
        public List<Fortissimo.Api.Mail.Mail> Gesendet { get; } = [];
        public Exception? Wirft { get; set; }

        public Task Sende(Fortissimo.Api.Mail.Mail mail)
        {
            if (Wirft is not null) throw Wirft;
            Gesendet.Add(mail);
            return Task.CompletedTask;
        }

        public Task SendePasswortReset(string empfaenger, string resetLink) => Task.CompletedTask;
    }

    private MailFake mail = null!;
    private ProtokollFake protokoll = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("users");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        adminId = (await db.Users.SingleAsync()).Id;
        var zweiter = new User { Email = "admin2@test.local", PasswordHash = "x", Role = Role.ADMINISTRATOR };
        var mitgliedUser = new User { Email = "m@test.local", PasswordHash = "x", Role = Role.MITGLIED };
        db.Users.AddRange(zweiter, mitgliedUser);
        var status = await db.StammdatenWerte.FirstAsync(w => w.Wert == "aktiv");
        var mitglied = new Mitglied { Vorname = "Max", Nachname = "Muster", MitgliedsstatusId = status.Id };
        db.Mitglieder.Add(mitglied);
        await db.SaveChangesAsync();
        zweiterAdminId = zweiter.Id; mitgliedUserId = mitgliedUser.Id; mitgliedId = mitglied.Id;
        mail = new MailFake();
        protokoll = new ProtokollFake();
        // Echtes Reset-Repository, keine Attrappe: Nur so laesst sich pruefen, dass der
        // Einladungslink tatsaechlich als Token in der Datenbank landet - und damit
        // einloesbar ist. Eine Attrappe wuerde genau das nicht belegen.
        var einladung = new Einladung(
            new PasswordResetRepository(db), mail, protokoll,
            TestKonfiguration.Mit(("VEREINSNAME", "Testverein"), ("APP_BASIS_URL", "https://test.local")),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<Einladung>.Instance);
        service = new UsersService(new UsersRepository(db), db, einladung);
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    private static UpdateUserDto Aktiv(bool v) => new() { Aktiv = Feld<bool?>.Mit(v) };
    private static UpdateUserDto Rolle(Role r) => new() { Role = Feld<Role?>.Mit(r) };

    [Test] public void Unbekannter_Benutzer_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, Aktiv(false), adminId))!.StatusCode, Is.EqualTo(404));

    [Test] public void Selbst_deaktivieren_ist_400() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(adminId, Aktiv(false), adminId))!.StatusCode, Is.EqualTo(400));

    [Test] public void Eigene_Rolle_aendern_ist_400() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(adminId, Rolle(Role.VERWALTUNG), adminId))!.StatusCode, Is.EqualTo(400));

    [Test]
    public async Task Letzter_aktiver_Administrator_kann_weder_deaktiviert_noch_herabgestuft_werden()
    {
        await service.Update(zweiterAdminId, Aktiv(false), adminId); // jetzt ist admin der letzte
        var f1 = Assert.ThrowsAsync<HttpFehler>(() => service.Update(adminId, Aktiv(false), zweiterAdminId))!;
        var f2 = Assert.ThrowsAsync<HttpFehler>(() => service.Update(adminId, Rolle(Role.VERWALTUNG), zweiterAdminId))!;
        Assert.That(f1.Message, Does.Contain("letzte aktive Administrator"));
        Assert.That(f2.StatusCode, Is.EqualTo(400));
    }

    [Test]
    public async Task Deaktivieren_geht_wenn_ein_weiterer_Administrator_aktiv_bleibt()
    {
        var b = await service.Update(zweiterAdminId, Aktiv(false), adminId);
        Assert.That(b.Aktiv, Is.False);
    }

    [Test]
    public async Task Create_hasht_das_Passwort_und_setzt_mussPasswortAendern()
    {
        var b = await service.Create(new CreateUserDto { Email = "neu@example.org", Passwort = "sicher-genug-123", Role = Role.MITGLIED });
        var u = await db.Users.SingleAsync(x => x.Id == b.Id);
        Assert.That(u.PasswordHash, Does.StartWith("$2"));
        Assert.That(BCrypt.Net.BCrypt.Verify("sicher-genug-123", u.PasswordHash), Is.True);
        Assert.That(b.MussPasswortAendern, Is.True);
        Assert.That(b.Mitglied, Is.Null);
    }

    [Test]
    public async Task Create_mit_freiem_Mitglied_verknuepft_es()
    {
        var b = await service.Create(new CreateUserDto { Email = "verknuepft@example.org", Passwort = "sicher-genug-123", Role = Role.MITGLIED, MitgliedId = mitgliedId });
        Assert.That(b.Mitglied, Is.EqualTo(new MitgliedKurzDto(mitgliedId, "Max", "Muster")));
        Assert.That((await db.Mitglieder.SingleAsync(m => m.Id == mitgliedId)).UserId, Is.EqualTo(b.Id));
    }

    [Test]
    public async Task Create_mit_bereits_vergebenem_Mitglied_lehnt_ab_und_legt_keinen_Benutzer_an()
    {
        // mitgliedId zunaechst an einen bestehenden Benutzer binden, damit es "vergeben" ist.
        await service.Update(mitgliedUserId, new UpdateUserDto { MitgliedId = Feld<int?>.Mit(mitgliedId) }, adminId);
        var anzahlVorher = await db.Users.CountAsync();

        var f = Assert.ThrowsAsync<HttpFehler>(() => service.Create(new CreateUserDto
        {
            Email = "verwaist@example.org", Passwort = "sicher-genug-123", Role = Role.MITGLIED, MitgliedId = mitgliedId,
        }))!;
        Assert.That(f.StatusCode, Is.EqualTo(400));
        // Kein verwaistes Konto: erst pruefen, dann anlegen (siehe UsersService.Create).
        Assert.That(await db.Users.CountAsync(), Is.EqualTo(anzahlVorher));
    }

    [Test]
    public async Task Erneutes_Speichern_derselben_Mitglied_Verknuepfung_ist_idempotent()
    {
        await service.Update(mitgliedUserId, new UpdateUserDto { MitgliedId = Feld<int?>.Mit(mitgliedId) }, adminId);
        // Derselbe Benutzer, dieselbe Verknuepfung noch einmal speichern - mitglied.UserId
        // ist bereits mitgliedUserId, also darf das nicht als "an einen anderen vergeben"
        // gelten (siehe PruefeMitgliedVerknuepfbar: mitglied.UserId != userId).
        var b = await service.Update(mitgliedUserId, new UpdateUserDto { MitgliedId = Feld<int?>.Mit(mitgliedId) }, adminId);
        Assert.That(b.Mitglied, Is.EqualTo(new MitgliedKurzDto(mitgliedId, "Max", "Muster")));
    }

    [Test]
    public async Task SetPassword_setzt_mussPasswortAendern_und_erhoeht_tokenVersion()
    {
        var vorher = (await service.FindById(mitgliedUserId)).TokenVersion;
        var b = await service.SetPassword(mitgliedUserId, new SetPasswordDto { Passwort = "neues-passwort-123" });
        Assert.That(b.MussPasswortAendern, Is.True);
        Assert.That(b.TokenVersion, Is.EqualTo(vorher + 1));
    }

    [Test]
    public async Task Liefert_niemals_den_Hash_und_verknuepft_Mitglieder()
    {
        var b = await service.Update(mitgliedUserId, new UpdateUserDto { MitgliedId = Feld<int?>.Mit(mitgliedId) }, adminId);
        Assert.That(b.Mitglied, Is.EqualTo(new MitgliedKurzDto(mitgliedId, "Max", "Muster")));
        Assert.That(typeof(BenutzerDto).GetProperty("PasswordHash"), Is.Null);

        // Bereits vergeben -> 400, bestehende Verknuepfung bleibt
        var f = Assert.ThrowsAsync<HttpFehler>(() => service.Update(zweiterAdminId, new UpdateUserDto { MitgliedId = Feld<int?>.Mit(mitgliedId) }, adminId))!;
        Assert.That(f.StatusCode, Is.EqualTo(400));
        Assert.That((await db.Mitglieder.SingleAsync(m => m.Id == mitgliedId)).UserId, Is.EqualTo(mitgliedUserId));

        // null loest die Verknuepfung
        var geloest = await service.Update(mitgliedUserId, new UpdateUserDto { MitgliedId = Feld<int?>.Mit(null) }, adminId);
        Assert.That(geloest.Mitglied, Is.Null);
        // fehlendes Feld aendert nichts
        var unveraendert = await service.Update(mitgliedUserId, new UpdateUserDto { MitgliedId = Feld<int?>.Mit(mitgliedId) }, adminId);
        unveraendert = await service.Update(mitgliedUserId, new UpdateUserDto(), adminId);
        Assert.That(unveraendert.Mitglied, Is.Not.Null);
    }

    // --- Zugangsdaten per E-Mail (v3.1.13) ------------------------------------------
    //
    // Anlass: „ich muss jetzt jeden neuen User händisch informieren - das ist lästig."
    // Verschickt wird ein einmaliger Link, kein Passwort im Klartext (Entscheidung des
    // Nutzers vom 2026-09-16).

    private static CreateUserDto NeuerBenutzer(bool einladung) => new()
    {
        Email = "neu@test.local", Passwort = "einLangesPasswort123", Role = Role.MITGLIED,
        EinladungSenden = einladung,
    };

    /// **Der Kern.** Ohne Haken bleibt alles wie bisher, mit Haken geht eine Mail raus.
    ///
    /// SABOTAGE: In `UsersService.Create` das `if (dto.EinladungSenden)` entfernen - dann
    /// verschickt auch der Fall ohne Haken Post, und die erste Prüfung wird rot.
    [TestCase(false, 0)]
    [TestCase(true, 1)]
    public async Task Eine_Einladung_geht_nur_auf_Wunsch_raus(bool einladung, int erwartet)
    {
        await service.Create(NeuerBenutzer(einladung));

        Assert.That(mail.Gesendet, Has.Count.EqualTo(erwartet));
    }

    /// Die Mail geht an den neuen Benutzer und trägt einen Link, kein Passwort.
    [Test]
    public async Task Die_Einladung_traegt_einen_Link_und_kein_Passwort()
    {
        await service.Create(NeuerBenutzer(einladung: true));

        var gesendet = mail.Gesendet.Single();
        Assert.Multiple(() =>
        {
            Assert.That(gesendet.An, Is.EqualTo("neu@test.local"));
            Assert.That(gesendet.Betreff, Does.Contain("Testverein"));
            Assert.That(gesendet.Text, Does.Contain("https://test.local/passwort-zuruecksetzen?token="));
            Assert.That(gesendet.Text, Does.Not.Contain("einLangesPasswort123"),
                "ein Passwort im Klartext war ausdrücklich nicht gewollt");
            // Fiel erst in der Ende-zu-Ende-Probe auf: Der Brief begann kleingeschrieben
            // ("für dich wurde..."), weil keine Prüfung je den Satzanfang ansah.
            Assert.That(char.IsUpper(gesendet.Text[0]), Is.True, $"Brief beginnt mit: {gesendet.Text[..20]}");
        });
    }

    /// **Die eigentliche Gegenprobe:** Der Link im Mailtext muss sich auch einlösen lassen.
    /// Token und Hash werden an zwei Stellen gebildet (`Einladung` schreibt, `AuthService`
    /// liest); liefen sie auseinander, käme die Mail an und der Link führte ins Leere -
    /// ein Fehler, den keine der Prüfungen oben bemerken würde.
    [Test]
    public async Task Der_Link_aus_der_Einladung_ist_einloesbar()
    {
        await service.Create(NeuerBenutzer(einladung: true));

        var text = mail.Gesendet.Single().Text;
        var token = text.Split("?token=")[1].Split('\n')[0].Trim();
        var eintrag = await db.PasswordResetTokens.AsNoTracking()
            .SingleOrDefaultAsync(t => t.TokenHash == AuthService.Hash(token));

        Assert.Multiple(() =>
        {
            Assert.That(eintrag, Is.Not.Null, "der Token aus der Mail muss in der Datenbank stehen");
            Assert.That(eintrag!.UsedAt, Is.Null, "noch nicht eingelöst");
            Assert.That(eintrag.ExpiresAt, Is.GreaterThan(DateTime.UtcNow.AddDays(6)),
                "die Frist ist die lange der Einladung, nicht die Stunde des Zurücksetzens");
        });
    }

    /// Ein misslungener Versand darf das Konto nicht mitreissen. Es ist angelegt, und die
    /// Einladung lässt sich über „Passwort zurücksetzen" nachholen - ein zurückgerollter
    /// Anlegevorgang wäre die schlechtere Antwort.
    [Test]
    public async Task Ein_Mailfehler_laesst_das_Konto_trotzdem_stehen()
    {
        mail.Wirft = new InvalidOperationException("SMTP tot");

        var angelegt = await service.Create(NeuerBenutzer(einladung: true));

        Assert.Multiple(() =>
        {
            Assert.That(angelegt.Email, Is.EqualTo("neu@test.local"));
            Assert.That(protokoll.Warnungen, Has.Some.Matches<(ProtokollBereich Bereich, string Text, string? Details, string? Benutzer)>(
                w => w.Text.Contains("konnten nicht versendet werden")),
                "der Fehlschlag darf nicht stillschweigend verschwinden");
        });
    }

    /// Auch das Zurücksetzen kann einladen - dieselbe Mail, derselbe Haken.
    [Test]
    public async Task Auch_das_Zuruecksetzen_kann_die_Zugangsdaten_verschicken()
    {
        await service.SetPassword(mitgliedUserId, new SetPasswordDto { Passwort = "einLangesPasswort123", EinladungSenden = true });

        Assert.That(mail.Gesendet.Single().An, Is.EqualTo("m@test.local"));
    }

    /// Gegenprobe dazu: ohne Haken kein Versand.
    [Test]
    public async Task Zuruecksetzen_ohne_Haken_verschickt_nichts()
    {
        await service.SetPassword(mitgliedUserId, new SetPasswordDto { Passwort = "einLangesPasswort123" });

        Assert.That(mail.Gesendet, Is.Empty);
    }

    /// Zwei Einladungen hintereinander: Nur die zweite gilt. Sonst hätte jemand, der
    /// versehentlich zweimal einlädt, zwei gleichzeitig gültige Links im Umlauf.
    [Test]
    public async Task Eine_zweite_Einladung_entwertet_die_erste()
    {
        var benutzer = await service.Create(NeuerBenutzer(einladung: true));
        await service.SetPassword(benutzer.Id, new SetPasswordDto { Passwort = "einLangesPasswort123", EinladungSenden = true });

        var ersterToken = mail.Gesendet[0].Text.Split("?token=")[1].Split('\n')[0].Trim();
        // AsNoTracking ist hier nicht Beiwerk: `EntwerteAlleOffenen` schreibt über
        // `ExecuteUpdateAsync` und umgeht damit den Change Tracker. Ohne diesen Zusatz
        // käme der beim Anlegen getrackte Eintrag aus der Identity Map zurück - mit
        // `UsedAt = null`, obwohl die Datenbank längst etwas anderes sagt. In Produktion
        // fällt das nicht an: Dort ist jede Anfrage ein eigener Scope mit eigenem Kontext.
        var erster = await db.PasswordResetTokens.AsNoTracking()
            .SingleAsync(t => t.TokenHash == AuthService.Hash(ersterToken));

        Assert.That(erster.UsedAt, Is.Not.Null, "der erste Link muss entwertet sein");
    }


    // --- Löschen (v3.1.14) ------------------------------------------------------------
    //
    // Der Nutzer am 2026-09-16: „benutzer müssen löschbar sein - das ist auch unkritisch,
    // weil keine mitgliedsdaten davon betroffen sind." Fachlich stimmt das; technisch
    // hängen fünf Fremdschlüssel am Konto, und drei davon dürfen NICHT mitgelöscht werden.

    /// **Der Kern der Zusicherung des Nutzers:** Das Mitglied überlebt das Löschen seines
    /// Kontos und verliert nur den Zugang.
    ///
    /// **Was dieser Test NICHT belegt** (am 2026-09-16 durch Ausbau nachgeprüft): Er wird
    /// nicht rot, wenn man `LoeseBisherigeVerknuepfung` aus `Delete` entfernt - die
    /// Datenbank setzt `Mitglied.userId` über `ON DELETE SET NULL` ohnehin selbst, und
    /// `AsNoTracking` liest genau das frisch. Der Aufruf im Dienst bleibt trotzdem: Ohne
    /// ihn behielte eine im selben DbContext bereits verfolgte Mitglied-Instanz ihren
    /// alten Wert, und eine Folgeabfrage im gleichen Request bekäme sie aus der Identity
    /// Map zurück. Geprüft wird hier also das Ergebnis, nicht wer es bewirkt - und die
    /// Datenbankregel ist der eigentliche Träger der Zusicherung.
    [Test]
    public async Task Ein_geloeschtes_Konto_nimmt_das_Mitglied_nicht_mit()
    {
        await service.Update(mitgliedUserId, new UpdateUserDto { MitgliedId = Feld<int?>.Mit(mitgliedId) }, adminId);

        await service.Delete(mitgliedUserId, adminId);

        var mitglied = await db.Mitglieder.AsNoTracking().SingleAsync(m => m.Id == mitgliedId);
        Assert.Multiple(() =>
        {
            Assert.That(mitglied.UserId, Is.Null, "die Verknüpfung ist gelöst");
            Assert.That(db.Users.Any(u => u.Id == mitgliedUserId), Is.False, "das Konto ist weg");
        });
    }

    /// Offene Zugangslinks stehen auf RESTRICT und blockierten das Löschen, bis sie
    /// mitentfernt werden - genau der Fall, der ohne eigenen Schritt eine 500 ergäbe.
    [Test]
    public async Task Offene_Zugangslinks_blockieren_das_Loeschen_nicht()
    {
        db.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = mitgliedUserId, TokenHash = "abc", ExpiresAt = DateTime.UtcNow.AddDays(1), CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        await service.Delete(mitgliedUserId, adminId);

        Assert.That(db.PasswordResetTokens.Any(t => t.UserId == mitgliedUserId), Is.False);
    }

    /// Wer sein eigenes Konto löscht, sperrt sich mitten im Vorgang aus - dieselbe Sperre
    /// wie beim Deaktivieren.
    [Test]
    public void Das_eigene_Konto_laesst_sich_nicht_loeschen() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Delete(adminId, adminId))!.StatusCode, Is.EqualTo(400));

    /// Ohne den letzten Administrator käme niemand mehr an die Benutzerverwaltung heran.
    [Test]
    public async Task Der_letzte_aktive_Administrator_laesst_sich_nicht_loeschen()
    {
        // Den zweiten Admin abschalten - dann ist der Aufrufer selbst der letzte, und
        // gelöscht werden soll trotzdem ein anderer: zweiterAdminId.
        await service.Update(zweiterAdminId, Aktiv(false), adminId);
        // Jetzt ist nur noch `adminId` aktiv. Ein Versuch, ihn zu löschen, kommt von einem
        // anderen Konto - sonst griffe schon die Selbstsperre oben.
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Delete(adminId, mitgliedUserId));

        Assert.Multiple(() =>
        {
            Assert.That(fehler!.StatusCode, Is.EqualTo(400));
            Assert.That(db.Users.Any(u => u.Id == adminId), Is.True, "und er steht noch");
        });
    }

    /// Ein DEAKTIVIERTER Administrator darf weg - er zählt nicht mehr zu den aktiven, an
    /// denen die Verwaltung hängt.
    [Test]
    public async Task Ein_deaktivierter_Administrator_laesst_sich_loeschen()
    {
        await service.Update(zweiterAdminId, Aktiv(false), adminId);

        await service.Delete(zweiterAdminId, adminId);

        Assert.That(db.Users.Any(u => u.Id == zweiterAdminId), Is.False);
    }

    [Test]
    public void Ein_unbekanntes_Konto_ist_beim_Loeschen_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Delete(9999, adminId))!.StatusCode, Is.EqualTo(404));

    /// Die Adresse kommt zurück, weil der Controller sie fürs Ereignisprotokoll braucht -
    /// danach gibt es sie nirgends mehr.
    [Test]
    public async Task Das_Loeschen_liefert_die_Adresse_fuers_Protokoll()
    {
        var email = await service.Delete(mitgliedUserId, adminId);

        Assert.That(email, Is.EqualTo("m@test.local"));
    }

}
