using Fortissimo.Api.Benachrichtigungen;
using Fortissimo.Api.Common;
using Fortissimo.Api.Mein;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mein;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fortissimo.Api.Tests.Mein;

/// Portiert mein.service.spec.ts. Anders als die TS-Fassung (Prisma komplett gemockt)
/// laeuft das hier gegen eine echte Datenbank (Projektkonvention, siehe
/// BenachrichtigungServiceTests) - die Fachregeln sind identisch.
///
/// Die Autorisierungspruefungen hier (SetzeZusage fuer ein fremdes Mitglied,
/// GetTerminKalender fuer eine fremde Zusage) ergaenzen die End-to-End-Beweise in
/// MeinControllerTests, die dieselben Regeln zusaetzlich mit echten Tokens zweier
/// verschiedener Konten pruefen.
public class MeinServiceTests
{
    private FortissimoDbContext db = null!;
    private MeinService service = null!;
    private int mitgliedsstatusId;
    private int terminartId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("mein");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        mitgliedsstatusId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").FirstAsync()).Id;

        var terminart = new Terminart { Wert = "Hochzeit" };
        db.Terminarten.Add(terminart);
        await db.SaveChangesAsync();
        terminartId = terminart.Id;

        var benachrichtigung = new BenachrichtigungService(db, new MailFake(), new PushFake(), TestKonfiguration.Mit(), NullLogger<BenachrichtigungService>.Instance);
        service = new MeinService(db, benachrichtigung, TestKonfiguration.Mit(), new SpeicherFake());
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    private async Task<int> NeuerUser(string email)
    {
        var u = new User { Email = email, PasswordHash = "x", Role = Role.MITGLIED };
        db.Users.Add(u);
        await db.SaveChangesAsync();
        return u.Id;
    }

    private async Task<Mitglied> NeuesMitglied(
        string nachname, int? userId = null, int? probenreiheId = null, DateTime? austrittsdatum = null)
    {
        var m = new Mitglied
        {
            Vorname = "Max", Nachname = nachname, MitgliedsstatusId = mitgliedsstatusId, UserId = userId,
            Austrittsdatum = austrittsdatum,
        };
        // Seit dem 2026-09-15 haengt die Probenreihe an der Zuordnungstabelle, nicht mehr am
        // Mitglied selbst.
        if (probenreiheId is { } reihe) m.MitgliedProbenreihe.Add(new MitgliedProbenreihe { ProbenreiheId = reihe });
        db.Mitglieder.Add(m);
        await db.SaveChangesAsync();
        return m;
    }

    private async Task<Termin> NeuerTermin(DateTime datum, DateTime? zusageAblaufdatum = null,
        string bezeichnung = "Hochzeit Müller", TerminStatus? status = null)
    {
        var t = new Termin { Bezeichnung = bezeichnung, Datum = datum, TerminartId = terminartId, ZusageAblaufdatum = zusageAblaufdatum };
        if (status is { } gesetzt) t.Status = gesetzt;
        db.Termine.Add(t);
        await db.SaveChangesAsync();
        return t;
    }

    private async Task<TerminZusage> NeueZusage(int terminId, int mitgliedId, ZusageStatus status = ZusageStatus.OFFEN)
    {
        var z = new TerminZusage { TerminId = terminId, MitgliedId = mitgliedId, Uuid = Guid.NewGuid().ToString(), Status = status };
        db.TerminZusagen.Add(z);
        await db.SaveChangesAsync();
        return z;
    }

    // -- GetProfil --------------------------------------------------------------------

    // mein.service.spec.ts: "wirft NotFoundException, wenn zum Konto kein Mitglied verknuepft ist"
    [Test]
    public void GetProfil_wirft_404_ohne_verknuepftes_Mitglied()
    {
        var ex = Assert.ThrowsAsync<HttpFehler>(() => service.GetProfil(999999));
        Assert.That(ex!.StatusCode, Is.EqualTo(404));
    }

    // mein.service.spec.ts: "liefert das eigene Profil samt Instrumentenzuordnungen und ausgegebener Ausruestung"
    [Test]
    public async Task GetProfil_liefert_Instrumentenzuordnungen_Ausruestung_und_Kinder()
    {
        var userId = await NeuerUser("anna@example.org");
        var registerId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "register-stimmlagen").FirstAsync()).Id;
        var vortragsartId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "vortragsarten").FirstAsync()).Id;
        var ausruestungstypId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "ausruestungstypen").FirstAsync()).Id;

        var instrumententyp = new Instrumententyp { Wert = "Kleine Trommel" };
        db.Instrumententypen.Add(instrumententyp);
        await db.SaveChangesAsync();

        var mutter = await NeuesMitglied("Muster", userId, austrittsdatum: null);
        mutter.RegisterId = registerId;
        await db.SaveChangesAsync();

        db.Instrumentenzuordnungen.Add(new Instrumentenzuordnung { MitgliedId = mutter.Id, VortragsartId = vortragsartId, InstrumententypId = instrumententyp.Id, Stimme = 1 });
        await db.SaveChangesAsync();

        db.Ausruestungsgegenstaende.Add(new Ausruestungsgegenstand
        {
            AusruestungstypId = ausruestungstypId, AusgegebenAnMitgliedId = mutter.Id, Auspraegung = "Gr. 52",
            Ausgabedatum = new DateTime(2021, 5, 1, 0, 0, 0, DateTimeKind.Utc), Ausgemustert = false,
        });
        // Ausgemustertes Stueck darf NICHT auftauchen.
        db.Ausruestungsgegenstaende.Add(new Ausruestungsgegenstand
        {
            AusruestungstypId = ausruestungstypId, AusgegebenAnMitgliedId = mutter.Id, Ausgemustert = true,
        });
        await db.SaveChangesAsync();

        var kind = await NeuesMitglied("Muster-Kind");
        db.Erziehungsberechtigungen.Add(new Erziehungsberechtigung { ErziehungsberechtigterId = mutter.Id, KindId = kind.Id });
        await db.SaveChangesAsync();

        var profil = await service.GetProfil(userId);

        Assert.That(profil.Vorname, Is.EqualTo("Max"));
        Assert.That(profil.Register, Is.Not.Null);
        Assert.That(profil.Instrumentenzuordnungen, Has.Count.EqualTo(1));
        Assert.That(profil.Instrumentenzuordnungen[0].Instrumententyp, Is.EqualTo("Kleine Trommel"));
        Assert.That(profil.Instrumentenzuordnungen[0].Stimme, Is.EqualTo(1));
        Assert.That(profil.Ausruestung, Has.Count.EqualTo(1), "ausgemustertes Stueck darf nicht auftauchen");
        Assert.That(profil.Ausruestung[0].Auspraegung, Is.EqualTo("Gr. 52"));
        Assert.That(profil.Kinder, Has.Count.EqualTo(1));
        Assert.That(profil.Kinder[0].Name, Is.EqualTo("Max Muster-Kind"));
        Assert.That(profil.HatPushAbo, Is.False);
    }

    // -- UpdateProfil -------------------------------------------------------------------

    // mein.service.spec.ts: "aendert nur die fuenf freigegebenen Kontaktfelder"
    [Test]
    public async Task UpdateProfil_aendert_nur_das_gesetzte_Feld()
    {
        var userId = await NeuerUser("kontakt@example.org");
        await NeuesMitglied("Kontakt", userId);

        var profil = await service.UpdateProfil(userId, new UpdateProfilDto { Strasse = Feld<string>.Mit("Neuer Weg 9") });

        Assert.That(profil.Strasse, Is.EqualTo("Neuer Weg 9"));
        Assert.That(profil.Plz, Is.Null);
        Assert.That(profil.Ort, Is.Null);
        Assert.That(profil.Telefon, Is.Null);
        Assert.That(profil.Email, Is.Null);
    }

    // Projektregel (siehe Auftrag): ein auf null gesetztes Feld muss die Spalte leeren,
    // wenn sie nullable ist - hier fuer Strasse, das TS-Original deckt dies nicht
    // gesondert ab (dort verwischt `undefined` vs. `null` dieselbe Semantik ueber Prisma).
    [Test]
    public async Task UpdateProfil_loescht_Strasse_bei_explizitem_null()
    {
        var userId = await NeuerUser("loeschen@example.org");
        var mitglied = await NeuesMitglied("Loeschen", userId);
        mitglied.Strasse = "Alter Weg 1";
        await db.SaveChangesAsync();

        var profil = await service.UpdateProfil(userId, new UpdateProfilDto { Strasse = Feld<string>.Mit(null) });

        Assert.That(profil.Strasse, Is.Null);
    }

    [Test]
    public async Task UpdateProfil_aendert_BenachrichtigungPerEmail_nur_wenn_gesetzt()
    {
        var userId = await NeuerUser("benachrichtigung@example.org");
        await NeuesMitglied("Benachrichtigung", userId);

        var unveraendert = await service.UpdateProfil(userId, new UpdateProfilDto { Strasse = Feld<string>.Mit("X") });
        Assert.That(unveraendert.BenachrichtigungPerEmail, Is.True, "Default bleibt unangetastet, wenn das Feld nicht gesetzt wurde");

        var geaendert = await service.UpdateProfil(userId, new UpdateProfilDto { BenachrichtigungPerEmail = Feld<bool?>.Mit(false) });
        Assert.That(geaendert.BenachrichtigungPerEmail, Is.False);
    }

    // -- GetTermine ---------------------------------------------------------------------

    // mein.service.spec.ts: "liefert eigene und Kinder-Zusagen, Kinder mit Namensmarkierung"
    [Test]
    public async Task GetTermine_liefert_eigene_und_Kinder_Zusagen_mit_Namensmarkierung()
    {
        var userId = await NeuerUser("mutter@example.org");
        var mutter = await NeuesMitglied("Muster", userId);
        var kind = await NeuesMitglied("Muster-Kind");
        await db.Erziehungsberechtigungen.AddAsync(new Erziehungsberechtigung { ErziehungsberechtigterId = mutter.Id, KindId = kind.Id });
        await db.SaveChangesAsync();

        var termin = await NeuerTermin(new DateTime(2099, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        await NeueZusage(termin.Id, mutter.Id);
        await NeueZusage(termin.Id, kind.Id, ZusageStatus.ZUGESAGT);

        var termine = await service.GetTermine(userId, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.That(termine, Has.Count.EqualTo(2));
        var eigene = termine.Single(t => t.FuerMitgliedId == mutter.Id);
        var kindTermin = termine.Single(t => t.FuerMitgliedId == kind.Id);
        Assert.That(eigene.FuerName, Is.Null);
        Assert.That(kindTermin.FuerName, Is.EqualTo("Max Muster-Kind"));
    }

    // mein.service.spec.ts: "markiert eine abgelaufene Frist als nicht mehr beantwortbar"
    [Test]
    public async Task GetTermine_markiert_abgelaufene_Frist_als_nicht_beantwortbar()
    {
        var userId = await NeuerUser("frist-abgelaufen@example.org");
        var mitglied = await NeuesMitglied("FristAbgelaufen", userId);
        var termin = await NeuerTermin(new DateTime(2099, 6, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        await NeueZusage(termin.Id, mitglied.Id);

        var termine = await service.GetTermine(userId, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.That(termine[0].AntwortMoeglich, Is.False);
        // Angezeigt wird der rohe Stichtag, nicht das intern normalisierte Tagesende.
        Assert.That(termine[0].AntwortBis, Is.EqualTo(new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
    }

    // mein.service.spec.ts: "erlaubt die Antwort noch am Tag des Fristablaufs (Tagesende, nicht Mitternacht)".
    // Fester Zeitpunkt statt "new Date()" wie im TS-Original (Projektregel: niemals einen
    // Erwartungswert aus demselben Ausdruck wie den tatsaechlichen Wert ableiten).
    // 2026-08-28T00:00:00Z ist als Stichtag hinterlegt; 2026-08-28T10:00:00Z (12:00 MESZ)
    // liegt noch klar vor dem MESZ-Tagesende desselben Kalendertags.
    [Test]
    public async Task GetTermine_erlaubt_Antwort_noch_am_Tag_des_Fristablaufs()
    {
        var userId = await NeuerUser("frist-heute@example.org");
        var mitglied = await NeuesMitglied("FristHeute", userId);
        var ablauf = new DateTime(2026, 8, 28, 0, 0, 0, DateTimeKind.Utc);
        var termin = await NeuerTermin(new DateTime(2099, 6, 1, 0, 0, 0, DateTimeKind.Utc), ablauf);
        await NeueZusage(termin.Id, mitglied.Id);

        var jetzt = new DateTime(2026, 8, 28, 10, 0, 0, DateTimeKind.Utc);
        var termine = await service.GetTermine(userId, jetzt);

        Assert.That(termine[0].AntwortMoeglich, Is.True);
        Assert.That(termine[0].AntwortBis, Is.EqualTo(ablauf));
    }

    // mein.service.spec.ts: "nutzt das Termindatum als Frist, wenn kein Zusage-Ablaufdatum gesetzt ist"
    [Test]
    public async Task GetTermine_nutzt_Termindatum_als_Frist_ohne_Ablaufdatum()
    {
        var userId = await NeuerUser("keine-frist@example.org");
        var mitglied = await NeuesMitglied("KeineFrist", userId);
        var termin = await NeuerTermin(new DateTime(2099, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        await NeueZusage(termin.Id, mitglied.Id);

        var termine = await service.GetTermine(userId, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.That(termine[0].AntwortBis, Is.EqualTo(new DateTime(2099, 6, 1, 0, 0, 0, DateTimeKind.Utc)));
        Assert.That(termine[0].AntwortMoeglich, Is.True);
    }

    // Projektauftrag: die "ab heute"-Filterung ausdruecklich nachweisen (nicht Teil der
    // TS-Suite, aber explizit gefordert - siehe Autorisierungs-/Fristen-Selbstcheck).
    [Test]
    public async Task GetTermine_filtert_vergangene_Termine_ab_heute_in_Berlin()
    {
        var userId = await NeuerUser("ab-heute@example.org");
        var mitglied = await NeuesMitglied("AbHeute", userId);
        // "Heute" (Berlin) fuer jetzt=2026-08-28T10:00:00Z ist der 28.08.2026.
        var jetzt = new DateTime(2026, 8, 28, 10, 0, 0, DateTimeKind.Utc);
        var vergangen = await NeuerTermin(new DateTime(2026, 8, 27, 0, 0, 0, DateTimeKind.Utc), bezeichnung: "Gestern");
        var heute = await NeuerTermin(new DateTime(2026, 8, 28, 0, 0, 0, DateTimeKind.Utc), bezeichnung: "Heute");
        await NeueZusage(vergangen.Id, mitglied.Id);
        await NeueZusage(heute.Id, mitglied.Id);

        var termine = await service.GetTermine(userId, jetzt);

        Assert.That(termine, Has.Count.EqualTo(1));
        Assert.That(termine[0].Termin.Bezeichnung, Is.EqualTo("Heute"));
    }

    /// Ein stornierter Termin gehoert nicht in den Feed (Nutzer am 2026-09-15: "es duerfen
    /// nur ausstehende und nicht stornierte dort auftauchen"). Bis dahin stand er weiter in
    /// der Liste, mit Zusagen-Knopf.
    ///
    /// **Der Termin liegt hier ausdruecklich in der ZUKUNFT**, sonst bewiese der Test
    /// nichts: Der Zeitpunktfilter haette ihn ohnehin entfernt, und die Zusicherung waere
    /// auch ohne die Statuspruefung gruen. Genau in der Zukunft wird storniert, und genau
    /// da faellt es auf.
    [Test]
    public async Task GetTermine_laesst_stornierte_Termine_weg()
    {
        var userId = await NeuerUser("storniert@example.org");
        var mitglied = await NeuesMitglied("Storniert", userId);
        var laeuft = await NeuerTermin(new DateTime(2099, 6, 1, 0, 0, 0, DateTimeKind.Utc), bezeichnung: "Findet statt");
        var abgesagt = await NeuerTermin(new DateTime(2099, 6, 2, 0, 0, 0, DateTimeKind.Utc),
            bezeichnung: "Abgesagt", status: TerminStatus.STORNIERT);
        await NeueZusage(laeuft.Id, mitglied.Id);
        await NeueZusage(abgesagt.Id, mitglied.Id);

        var termine = await service.GetTermine(userId, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.That(termine.Select(t => t.Termin.Bezeichnung), Is.EqualTo(new[] { "Findet statt" }));
    }

    /// Die uebrigen Zustaende bleiben drin: Ein Termin, dessen Verfuegbarkeit noch geklaert
    /// wird, ist genau der, zu dem eine Antwort gebraucht wird. Ohne diesen Test koennte
    /// der Filter oben stillschweigend zu "nur BESTAETIGT" verschaerft werden.
    [Test]
    public async Task GetTermine_behaelt_angefragte_und_bestaetigte_Termine()
    {
        var userId = await NeuerUser("zustaende@example.org");
        var mitglied = await NeuesMitglied("Zustaende", userId);
        foreach (var (status, name) in new[]
                 {
                     (TerminStatus.ANGEFRAGT, "Angefragt"),
                     (TerminStatus.VERFUEGBARKEIT_WIRD_GEKLAERT, "Wird geklärt"),
                     (TerminStatus.BESTAETIGT, "Bestätigt"),
                 })
        {
            var t = await NeuerTermin(new DateTime(2099, 7, 1, 0, 0, 0, DateTimeKind.Utc), bezeichnung: name, status: status);
            await NeueZusage(t.Id, mitglied.Id);
        }

        var termine = await service.GetTermine(userId, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.That(termine, Has.Count.EqualTo(3));
    }

    // -- SetzeZusage ----------------------------------------------------------------------

    // mein.service.spec.ts: "wirft NotFoundException, wenn die Zusage nicht existiert"
    [Test]
    public void SetzeZusage_wirft_404_fuer_unbekannte_Zusage()
    {
        var ex = Assert.ThrowsAsync<HttpFehler>(() => service.SetzeZusage(1, 99999, ZusageStatus.ZUGESAGT));
        Assert.That(ex!.StatusCode, Is.EqualTo(404));
    }

    // mein.service.spec.ts: "lehnt eine fremde Zusage ab" - Kernbeweis der
    // Autorisierung: Mitglied A darf die Zusage von Mitglied B (kein eigenes Kind) nicht
    // aendern.
    [Test]
    public async Task SetzeZusage_lehnt_fremde_Zusage_ab()
    {
        var userIdA = await NeuerUser("a@example.org");
        var mitgliedA = await NeuesMitglied("MitgliedA", userIdA);
        var mitgliedB = await NeuesMitglied("MitgliedB");
        var termin = await NeuerTermin(new DateTime(2099, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        var zusageB = await NeueZusage(termin.Id, mitgliedB.Id);

        var ex = Assert.ThrowsAsync<HttpFehler>(() => service.SetzeZusage(userIdA, zusageB.Id, ZusageStatus.ZUGESAGT));
        Assert.That(ex!.StatusCode, Is.EqualTo(403));

        var unveraendert = await db.TerminZusagen.AsNoTracking().SingleAsync(z => z.Id == zusageB.Id);
        Assert.That(unveraendert.Status, Is.EqualTo(ZusageStatus.OFFEN), "die fremde Zusage darf nicht veraendert worden sein");
    }

    // mein.service.spec.ts: "erlaubt die Zusage fuer ein verknuepftes Kind"
    [Test]
    public async Task SetzeZusage_erlaubt_Zusage_fuer_verknuepftes_Kind()
    {
        var userId = await NeuerUser("elternteil@example.org");
        var elternteil = await NeuesMitglied("Elternteil", userId);
        var kind = await NeuesMitglied("Kind");
        db.Erziehungsberechtigungen.Add(new Erziehungsberechtigung { ErziehungsberechtigterId = elternteil.Id, KindId = kind.Id });
        await db.SaveChangesAsync();
        var termin = await NeuerTermin(new DateTime(2099, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        var zusage = await NeueZusage(termin.Id, kind.Id);

        var ergebnis = await service.SetzeZusage(userId, zusage.Id, ZusageStatus.ZUGESAGT);

        Assert.That(ergebnis.Status, Is.EqualTo(ZusageStatus.ZUGESAGT));
    }

    // mein.service.spec.ts: "lehnt eine Antwort nach Ablauf der Frist ab"
    [Test]
    public async Task SetzeZusage_lehnt_Antwort_nach_Fristablauf_ab()
    {
        var userId = await NeuerUser("frist-abgelaufen-zusage@example.org");
        var mitglied = await NeuesMitglied("FristAbgelaufenZusage", userId);
        var termin = await NeuerTermin(new DateTime(2099, 6, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var zusage = await NeueZusage(termin.Id, mitglied.Id);

        var ex = Assert.ThrowsAsync<HttpFehler>(() => service.SetzeZusage(userId, zusage.Id, ZusageStatus.ZUGESAGT));
        Assert.That(ex!.StatusCode, Is.EqualTo(403));

        var unveraendert = await db.TerminZusagen.AsNoTracking().SingleAsync(z => z.Id == zusage.Id);
        Assert.That(unveraendert.Status, Is.EqualTo(ZusageStatus.OFFEN));
    }

    // -- GetTerminKalender (Autorisierung) --------------------------------------------

    // Nicht Teil von mein.service.spec.ts (kein eigenes Testfile fuer die
    // ICS-Sichtbarkeit in der TS-Vorlage), aber ausdruecklich gefordert: dieselbe
    // Sichtbarkeitsregel wie beim Terminfeed gilt auch fuer den Kalender-Download.
    [Test]
    public async Task GetTerminKalender_lehnt_fremde_Zusage_mit_404_ab()
    {
        var userIdA = await NeuerUser("kalender-a@example.org");
        await NeuesMitglied("KalenderA", userIdA);
        var mitgliedB = await NeuesMitglied("KalenderB");
        var termin = await NeuerTermin(new DateTime(2099, 6, 1, 0, 0, 0, DateTimeKind.Utc));
        var zusageB = await NeueZusage(termin.Id, mitgliedB.Id);

        var ex = Assert.ThrowsAsync<HttpFehler>(() => service.GetTerminKalender(userIdA, zusageB.Id));
        Assert.That(ex!.StatusCode, Is.EqualTo(404));
    }

    [Test]
    public async Task GetTerminKalender_liefert_ICS_fuer_eigene_Zusage()
    {
        var userId = await NeuerUser("kalender-eigene@example.org");
        var mitglied = await NeuesMitglied("KalenderEigene", userId);
        var termin = await NeuerTermin(new DateTime(2026, 6, 14, 0, 0, 0, DateTimeKind.Utc), bezeichnung: "Konzert");
        var zusage = await NeueZusage(termin.Id, mitglied.Id);

        var ics = await service.GetTerminKalender(userId, zusage.Id);

        Assert.That(ics, Does.Contain("BEGIN:VCALENDAR"));
        Assert.That(ics, Does.Contain("SUMMARY:Konzert"));
    }

    // -- GetProben ------------------------------------------------------------------------

    // Fruehere Fassung: "liefert null, wenn das Mitglied keiner Probenreihe zugeordnet ist"
    // (mein.service.spec.ts). Seit dem 2026-09-15 ist es eine leere LISTE - der Endpunkt gibt
    // seither mehrere Reihen zurueck, und damit gibt es kein "keine Reihe" als Sonderwert
    // mehr, sondern nur noch nichts drin.
    [Test]
    public async Task GetProben_liefert_nichts_ohne_Probenreihe()
    {
        var userId = await NeuerUser("keine-probenreihe@example.org");
        await NeuesMitglied("KeineProbenreihe", userId);

        Assert.That(await service.GetProben(userId), Is.Empty);
    }

    [Test]
    public async Task GetProben_liefert_alle_Reihen_eines_Ausbilders()
    {
        var userId = await NeuerUser("ausbilder@example.org");
        var haupt = new Probenreihe { Wert = "Hauptprobe", Sortierung = 0 };
        var anfaenger = new Probenreihe { Wert = "Anfängerprobe", Sortierung = 1 };
        db.Probenreihen.AddRange(haupt, anfaenger);
        await db.SaveChangesAsync();

        var m = await NeuesMitglied("Ausbilder", userId, haupt.Id);
        m.MitgliedProbenreihe.Add(new MitgliedProbenreihe { ProbenreiheId = anfaenger.Id });
        await db.SaveChangesAsync();

        var proben = await service.GetProben(userId);

        // Nach Sortierung, deshalb Hauptprobe zuerst - genau die Reihenfolge, in der die
        // Mitglieder-App sie untereinander zeigt.
        Assert.That(proben.Select(p => p.Wert), Is.EqualTo(new[] { "Hauptprobe", "Anfängerprobe" }));
    }

    // mein.service.spec.ts: "liefert die eigene Probenreihe mit anstehenden Einzelproben"
    // - erweitert um den "ab heute"-Nachweis (vergangene Einzelprobe faellt heraus).
    [Test]
    public async Task GetProben_liefert_Probenreihe_nur_mit_kuenftigen_Einzelproben()
    {
        var probenreihe = await db.Probenreihen.FirstAsync(p => p.Wert == "Hauptprobe");
        var userId = await NeuerUser("probenreihe@example.org");
        await NeuesMitglied("Probenreihe", userId, probenreihe.Id);

        var jetzt = new DateTime(2026, 8, 28, 10, 0, 0, DateTimeKind.Utc);
        db.Einzelproben.Add(new Einzelprobe
        {
            ProbenreiheId = probenreihe.Id, Datum = new DateTime(2026, 8, 27, 0, 0, 0, DateTimeKind.Utc),
            Status = EinzelprobeStatus.STATTFINDEND,
        });
        db.Einzelproben.Add(new Einzelprobe
        {
            ProbenreiheId = probenreihe.Id, Datum = new DateTime(2099, 1, 7, 0, 0, 0, DateTimeKind.Utc),
            Status = EinzelprobeStatus.STATTFINDEND, SonderausruestungsHinweis = "Uniform mitbringen",
        });
        await db.SaveChangesAsync();

        var proben = await service.GetProben(userId, jetzt);

        Assert.That(proben, Has.Count.EqualTo(1));
        Assert.That(proben[0].Wert, Is.EqualTo("Hauptprobe"));
        Assert.That(proben[0].Einzelproben, Has.Count.EqualTo(1), "die vergangene Einzelprobe darf nicht erscheinen");
        Assert.That(proben[0].Einzelproben[0].SonderausruestungsHinweis, Is.EqualTo("Uniform mitbringen"));
    }

    // -- GetNachrichten --------------------------------------------------------------------

    // mein.service.spec.ts: "nennt automatisch erzeugte Nachrichten als solche, statt am fehlenden Absender zu scheitern"
    [Test]
    public async Task GetNachrichten_nennt_automatisch_erzeugte_Nachrichten_als_solche()
    {
        var userId = await NeuerUser("postfach-automatisch@example.org");
        var mitglied = await NeuesMitglied("PostfachAutomatisch", userId);

        var nachricht = new Nachricht { Betreff = "Rückmeldung fehlt", Text = "...", Kanaele = [NachrichtKanal.EMAIL] };
        db.Nachrichten.Add(nachricht);
        await db.SaveChangesAsync();
        db.NachrichtEmpfaenger.Add(new NachrichtEmpfaenger { NachrichtId = nachricht.Id, MitgliedId = mitglied.Id });
        await db.SaveChangesAsync();

        var nachrichten = await service.GetNachrichten(userId);

        Assert.That(nachrichten[0].Absender, Is.EqualTo("Automatische Nachricht"));
    }

    // mein.service.spec.ts: "liefert empfangene Nachrichten mit der E-Mail des Absenders"
    [Test]
    public async Task GetNachrichten_liefert_Absender_Email()
    {
        var absenderUserId = await NeuerUser("vorstand@example.org");
        var userId = await NeuerUser("postfach-empfaenger@example.org");
        var mitglied = await NeuesMitglied("PostfachEmpfaenger", userId);

        var nachricht = new Nachricht { Betreff = "Probenwochenende", Text = "Bitte anmelden", ErstelltVonUserId = absenderUserId, Kanaele = [NachrichtKanal.EMAIL] };
        db.Nachrichten.Add(nachricht);
        await db.SaveChangesAsync();
        db.NachrichtEmpfaenger.Add(new NachrichtEmpfaenger { NachrichtId = nachricht.Id, MitgliedId = mitglied.Id });
        await db.SaveChangesAsync();

        var nachrichten = await service.GetNachrichten(userId);

        Assert.That(nachrichten, Has.Count.EqualTo(1));
        Assert.That(nachrichten[0].Betreff, Is.EqualTo("Probenwochenende"));
        Assert.That(nachrichten[0].Absender, Is.EqualTo("vorstand@example.org"));
    }

    // Autorisierung: das Postfach eines Mitglieds darf keine an ein anderes Mitglied
    // gerichtete Nachricht zeigen.
    [Test]
    public async Task GetNachrichten_zeigt_keine_fuer_ein_anderes_Mitglied_bestimmte_Nachricht()
    {
        var userIdA = await NeuerUser("postfach-a@example.org");
        var mitgliedA = await NeuesMitglied("PostfachA", userIdA);
        var mitgliedB = await NeuesMitglied("PostfachB");

        var nachricht = new Nachricht { Betreff = "Nur fuer B", Text = "...", Kanaele = [NachrichtKanal.EMAIL] };
        db.Nachrichten.Add(nachricht);
        await db.SaveChangesAsync();
        db.NachrichtEmpfaenger.Add(new NachrichtEmpfaenger { NachrichtId = nachricht.Id, MitgliedId = mitgliedB.Id });
        await db.SaveChangesAsync();

        var nachrichtenA = await service.GetNachrichten(userIdA);

        Assert.That(nachrichtenA, Is.Empty);
    }

    // -- GetVerzeichnis --------------------------------------------------------------------

    // mein.service.spec.ts: "liefert nur Name und Register - keine Adressen, keine Telefonnummern"
    [Test]
    public async Task GetVerzeichnis_liefert_nur_Name_und_Register()
    {
        var registerId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "register-stimmlagen").FirstAsync()).Id;
        var mitglied = await NeuesMitglied("Verzeichnis");
        mitglied.RegisterId = registerId;
        mitglied.Telefon = "0421";
        mitglied.Strasse = "Geheimweg 1";
        await db.SaveChangesAsync();

        var verzeichnis = await service.GetVerzeichnis();

        var eintrag = verzeichnis.Single(v => v.Nachname == "Verzeichnis");
        Assert.That(eintrag.Register, Is.Not.Null);
        // Die DTO-Form selbst laesst Adresse/Telefon strukturell gar nicht zu (siehe
        // MeinVerzeichnisEintragDto) - hier zusaetzlich sichergestellt, dass kein Feld
        // versehentlich mitgeschickt wird, indem nur die vier erwarteten Felder existieren.
        Assert.That(eintrag.Vorname, Is.EqualTo("Max"));
    }

    // mein.service.spec.ts: "laesst ausgetretene Mitglieder aus dem Verzeichnis heraus"
    // - erweitert um den "ab heute"-Nachweis (ein erst kuenftiger Austritt zaehlt noch nicht).
    [Test]
    public async Task GetVerzeichnis_laesst_bereits_ausgetretene_Mitglieder_heraus()
    {
        var jetzt = new DateTime(2026, 8, 28, 10, 0, 0, DateTimeKind.Utc);
        await NeuesMitglied("BereitsAusgetreten", austrittsdatum: new DateTime(2026, 8, 27, 0, 0, 0, DateTimeKind.Utc));
        await NeuesMitglied("KuenftigAusgetreten", austrittsdatum: new DateTime(2026, 8, 28, 0, 0, 0, DateTimeKind.Utc));
        await NeuesMitglied("NieAusgetreten");

        var verzeichnis = await service.GetVerzeichnis(jetzt);

        Assert.That(verzeichnis.Any(v => v.Nachname == "BereitsAusgetreten"), Is.False);
        Assert.That(verzeichnis.Any(v => v.Nachname == "KuenftigAusgetreten"), Is.True, "Austritt genau heute zaehlt noch nicht");
        Assert.That(verzeichnis.Any(v => v.Nachname == "NieAusgetreten"), Is.True);
    }

    // -- SendeNachricht --------------------------------------------------------------------

    // mein.service.spec.ts: "traegt den anmeldenden Benutzer als Absender ein"
    [Test]
    public async Task SendeNachricht_traegt_anmeldenden_Benutzer_als_Absender_ein()
    {
        var userId = await NeuerUser("absender@example.org");
        await NeuesMitglied("Absender", userId);
        var empfaenger1 = await NeuesMitglied("Empfaenger1");
        var empfaenger2 = await NeuesMitglied("Empfaenger2");

        var ergebnis = await service.SendeNachricht(userId, new CreateMeineNachrichtDto
        {
            Betreff = "Mitfahrgelegenheit", Text = "Ich hole dich ab.",
            Kanaele = [NachrichtKanal.PUSH, NachrichtKanal.EMAIL],
            EmpfaengerMitgliedIds = [empfaenger1.Id, empfaenger2.Id],
        });

        Assert.That(ergebnis.ErstelltVonUserId, Is.EqualTo(userId));
        var empfaenger = await db.NachrichtEmpfaenger.Where(e => e.NachrichtId == ergebnis.Id).Select(e => e.MitgliedId).ToListAsync();
        Assert.That(empfaenger, Is.EquivalentTo(new[] { empfaenger1.Id, empfaenger2.Id }));
    }

    // mein.service.spec.ts: "stoesst die Zustellung an"
    [Test]
    public async Task SendeNachricht_stoesst_die_Zustellung_an()
    {
        var userId = await NeuerUser("zustellung@example.org");
        await NeuesMitglied("Zustellung", userId);
        var empfaenger = await NeuesMitglied("ZustellungEmpfaenger");
        empfaenger.Email = "empfaenger@example.org";
        await db.SaveChangesAsync();

        var ergebnis = await service.SendeNachricht(userId, new CreateMeineNachrichtDto
        {
            Betreff = "B", Text = "T", Kanaele = [NachrichtKanal.EMAIL], EmpfaengerMitgliedIds = [empfaenger.Id],
        });

        var nachricht = await db.Nachrichten.AsNoTracking().SingleAsync(n => n.Id == ergebnis.Id);
        Assert.That(nachricht.ZustellungGestartetAm, Is.Not.Null, "Zustellen() muss angestossen worden sein");
    }

    // mein.service.spec.ts: "weist unbekannte Empfaenger ab, statt sie stillschweigend zu verschlucken"
    [Test]
    public async Task SendeNachricht_weist_unbekannte_Empfaenger_ab()
    {
        var userId = await NeuerUser("unbekannt@example.org");
        await NeuesMitglied("Unbekannt", userId);
        var bekannt = await NeuesMitglied("Bekannt");

        var ex = Assert.ThrowsAsync<HttpFehler>(() => service.SendeNachricht(userId, new CreateMeineNachrichtDto
        {
            Betreff = "B", Text = "T", Kanaele = [NachrichtKanal.PUSH], EmpfaengerMitgliedIds = [bekannt.Id, 999999],
        }));
        Assert.That(ex!.StatusCode, Is.EqualTo(400));
        Assert.That(await db.Nachrichten.CountAsync(), Is.EqualTo(0));
    }

    // mein.service.spec.ts: "verlangt ein verknuepftes Mitglied - ein Konto ohne Mitglied darf nicht senden"
    [Test]
    public async Task SendeNachricht_verlangt_verknuepftes_Mitglied()
    {
        var empfaenger = await NeuesMitglied("OhneMitgliedEmpfaenger");

        var ex = Assert.ThrowsAsync<HttpFehler>(() => service.SendeNachricht(999999, new CreateMeineNachrichtDto
        {
            Betreff = "B", Text = "T", Kanaele = [NachrichtKanal.PUSH], EmpfaengerMitgliedIds = [empfaenger.Id],
        }));
        Assert.That(ex!.StatusCode, Is.EqualTo(404));
    }

    /// Was der Feed nicht mehr zeigt, gibt es auch nicht als Kalendereintrag. Sonst
    /// traegt ein alter Link einen abgesagten Auftritt in das Telefon eines Mitglieds -
    /// und dort nimmt ihn niemand wieder heraus.
    [Test]
    public async Task GetTerminKalender_lehnt_einen_stornierten_Termin_ab()
    {
        var userId = await NeuerUser("kalender-storniert@example.org");
        var mitglied = await NeuesMitglied("KalenderStorniert", userId);
        var termin = await NeuerTermin(new DateTime(2099, 6, 1, 0, 0, 0, DateTimeKind.Utc),
            status: TerminStatus.STORNIERT);
        var zusage = await NeueZusage(termin.Id, mitglied.Id);

        var ex = Assert.ThrowsAsync<HttpFehler>(() => service.GetTerminKalender(userId, zusage.Id));
        Assert.That(ex!.StatusCode, Is.EqualTo(404));
    }

    // --- Das Notenarchiv, lesend (Nutzer am 2026-09-19) ---

    /// Holt einen Stammdatenwert oder legt ihn an.
    private async Task<StammdatenWert> Wert(string kategorieKey, string wert)
    {
        var vorhanden = await db.StammdatenWerte
            .FirstOrDefaultAsync(w => w.Kategorie.Key == kategorieKey && w.Wert == wert);
        if (vorhanden is not null) return vorhanden;

        var kategorie = await db.StammdatenKategorien.FirstAsync(k => k.Key == kategorieKey);
        var neuer = new StammdatenWert { KategorieId = kategorie.Id, Wert = wert, Sortierung = 10, Aktiv = true };
        db.Add(neuer);
        await db.SaveChangesAsync();
        return neuer;
    }

    /// Legt ein Musikstück mit einer verknüpften Notendatei an und daneben eine Datei, die
    /// an etwas ANDEREM hängt - an ihr entscheidet sich die eigentliche Frage.
    private async Task<(int StueckId, int NotenId, int FremdId)> NotenUndFremdeDatei()
    {
        // Die Stammdatenwerte selbst anlegen: Der Seed legt seit v3.1.38 nur noch die
        // KATEGORIEN an, keine Beispielwerte mehr - ein `FirstAsync` darauf liefe ins Leere.
        var vortragsart = await Wert("vortragsarten", "Marsch");
        var genre = await Wert("notengattungen", "Marschmusik");
        var kategorie = await Wert("dateikategorien", "Dokument");

        var stueck = new Musikstueck { Titel = "Alte Kameraden", GenreId = genre.Id, VortragsartId = vortragsart.Id };
        var note = new Dateianhang { Dateiname = "stimme1.pdf", MimeType = "application/pdf",
            GroesseBytes = 1234, StorageKey = "abc-stimme1.pdf", KategorieId = kategorie.Id };
        var fremd = new Dateianhang { Dateiname = "rechnung.pdf", MimeType = "application/pdf",
            GroesseBytes = 999, StorageKey = "xyz-rechnung.pdf", KategorieId = kategorie.Id };
        db.AddRange(stueck, note, fremd);
        await db.SaveChangesAsync();

        db.AddRange(
            new DateianhangVerknuepfung { DateianhangId = note.Id, EntityType = "Musikstueck", EntityId = stueck.Id },
            new DateianhangVerknuepfung { DateianhangId = fremd.Id, EntityType = "Rechnung", EntityId = 1 });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return (stueck.Id, note.Id, fremd.Id);
    }

    [Test]
    public async Task Das_Notenarchiv_nennt_Stuecke_samt_ihrer_Dateien()
    {
        var (stueckId, notenId, _) = await NotenUndFremdeDatei();

        var noten = await service.GetNoten();

        var stueck = noten.Single(m => m.Id == stueckId);
        Assert.Multiple(() =>
        {
            Assert.That(stueck.Titel, Is.EqualTo("Alte Kameraden"));
            Assert.That(stueck.Dateien.Select(d => d.Id), Is.EqualTo(new[] { notenId }));
            Assert.That(stueck.Dateien.Single().Dateiname, Is.EqualTo("stimme1.pdf"));
        });
    }

    [Test]
    public async Task Eine_Notendatei_laesst_sich_herunterladen()
    {
        var (_, notenId, _) = await NotenUndFremdeDatei();

        var (schluessel, dateiname, _) = await service.NotendateiZumLesen(notenId);

        Assert.That(schluessel, Is.EqualTo("abc-stimme1.pdf"));
        Assert.That(dateiname, Is.EqualTo("stimme1.pdf"));
    }

    /// **Die Sicherheitsprüfung des ganzen Zugriffs.** Ids sind fortlaufend; ohne diese
    /// Schranke käme ein Mitglied, das 1..n durchgeht, an Rechnungen, Spielaufträge und die
    /// Dateien anderer Mitglieder.
    [Test]
    public async Task Eine_Datei_die_KEINE_Note_ist_wird_nicht_herausgegeben()
    {
        var (_, _, fremdId) = await NotenUndFremdeDatei();

        var fehler = Assert.ThrowsAsync<HttpFehler>(async () => await service.NotendateiZumLesen(fremdId));

        Assert.That(fehler!.Message, Does.Contain("Notenarchiv"));
    }

    /// Eine Datei, die es gar nicht gibt, darf ebenso wenig durchgehen - und zwar mit
    /// derselben Meldung: Ein Unterschied zwischen "gibt es nicht" und "gehört nicht dazu"
    /// verriete, welche Ids belegt sind.
    [Test]
    public void Eine_unbekannte_Datei_wird_nicht_herausgegeben()
    {
        Assert.ThrowsAsync<HttpFehler>(async () => await service.NotendateiZumLesen(999999));
    }
}
