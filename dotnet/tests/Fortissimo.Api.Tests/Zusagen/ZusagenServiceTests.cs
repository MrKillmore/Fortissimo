using Fortissimo.Api.Common;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Api.Zusagen;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Zusagen;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Zusagen;

public class ZusagenServiceTests
{
    private FortissimoDbContext db = null!;
    private ZusagenRepository repository = null!;
    private ZusagenService service = null!;
    private int terminartId;
    private int mitgliedsstatusId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("zusagen");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        mitgliedsstatusId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").FirstAsync()).Id;

        var terminart = new Terminart { Wert = "Hochzeit" };
        db.Terminarten.Add(terminart);
        await db.SaveChangesAsync();
        terminartId = terminart.Id;

        repository = new ZusagenRepository(db);
        service = new ZusagenService(repository);
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    private async Task<int> NeuerTermin(DateTime? datum = null)
    {
        var t = new Termin { Bezeichnung = "Hochzeit Müller", Datum = datum ?? new DateTime(2026, 6, 1), TerminartId = terminartId };
        db.Termine.Add(t);
        await db.SaveChangesAsync();
        return t.Id;
    }

    private async Task<int> NeuesMitglied(bool nimmtAnSpielterminenTeil = true, DateTime? austrittsdatum = null)
    {
        var m = new Mitglied
        {
            Vorname = "Max", Nachname = $"Muster-{Guid.NewGuid():N}", MitgliedsstatusId = mitgliedsstatusId,
            NimmtAnSpielterminenTeil = nimmtAnSpielterminenTeil, Austrittsdatum = austrittsdatum,
        };
        db.Mitglieder.Add(m);
        await db.SaveChangesAsync();
        return m.Id;
    }

    // zusagen.service.spec.ts: "lists all Zusagen for a Termin"
    [Test]
    public async Task Listet_alle_Zusagen_eines_Termins()
    {
        var terminId = await NeuerTermin();
        var mitgliedId = await NeuesMitglied();
        await service.Create(terminId, new CreateZusageDto { MitgliedId = mitgliedId });

        var zusagen = await service.FindAllForTermin(terminId);
        Assert.That(zusagen, Has.Count.EqualTo(1));
        Assert.That(zusagen[0].MitgliedId, Is.EqualTo(mitgliedId));
        Assert.That(zusagen[0].Uuid, Is.Not.Null.And.Not.Empty);
        Assert.That(zusagen[0].Status, Is.EqualTo(ZusageStatus.OFFEN));
    }

    // zusagen.service.spec.ts: "creates a Zusage"
    [Test]
    public async Task Legt_eine_Zusage_an()
    {
        var terminId = await NeuerTermin();
        var mitgliedId = await NeuesMitglied();
        var z = await service.Create(terminId, new CreateZusageDto { MitgliedId = mitgliedId });
        Assert.That(z.TerminId, Is.EqualTo(terminId));
        Assert.That(z.MitgliedId, Is.EqualTo(mitgliedId));
    }

    // zusagen.service.spec.ts: "throws NotFoundException when creating a Zusage for a non-existent Termin"
    [Test]
    public async Task Anlegen_fuer_unbekannten_Termin_ist_404()
    {
        var mitgliedId = await NeuesMitglied();
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Create(9999, new CreateZusageDto { MitgliedId = mitgliedId }))!.StatusCode, Is.EqualTo(404));
    }

    // zusagen.service.spec.ts: "throws NotFoundException when updating a non-existent Zusage"
    [Test]
    public void Aendern_einer_unbekannten_Zusage_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, new UpdateZusageDto { Status = ZusageStatus.ZUGESAGT }))!.StatusCode, Is.EqualTo(404));

    // zusagen.service.spec.ts: "updates the status of an existing Zusage"
    [Test]
    public async Task Aendert_den_Status_einer_bestehenden_Zusage()
    {
        var terminId = await NeuerTermin();
        var mitgliedId = await NeuesMitglied();
        var z = await service.Create(terminId, new CreateZusageDto { MitgliedId = mitgliedId });
        var geaendert = await service.Update(z.Id, new UpdateZusageDto { Status = ZusageStatus.ZUGESAGT });
        Assert.That(geaendert.Status, Is.EqualTo(ZusageStatus.ZUGESAGT));
    }

    // zusagen.service.spec.ts: "throws NotFoundException when deleting a non-existent Zusage"
    [Test]
    public void Loeschen_einer_unbekannten_Zusage_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Delete(9999))!.StatusCode, Is.EqualTo(404));

    // zusagen.service.spec.ts: "deletes an existing Zusage"
    [Test]
    public async Task Loescht_eine_bestehende_Zusage()
    {
        var terminId = await NeuerTermin();
        var mitgliedId = await NeuesMitglied();
        var z = await service.Create(terminId, new CreateZusageDto { MitgliedId = mitgliedId });
        await service.Delete(z.Id);
        Assert.That(await db.TerminZusagen.CountAsync(x => x.Id == z.Id), Is.EqualTo(0));
    }

    /// **Der Fall, der bis zum 2026-09-16 fehlte - und genau der, der produktiv auftrat.**
    ///
    /// Der Test darueber loescht eine Zusage, zu der noch nie eine Erinnerung lief. Damit
    /// war er gruen, waehrend das einzelne Loeschen in der Anwendung scheiterte, sobald
    /// eine Erinnerung DA war: Der Fremdschluessel steht auf `Restrict`, PostgreSQL wirft
    /// 23503, daraus wurde eine 500. Produktiv laeuft die Erinnerungsautomatik jede
    /// Nacht - dort traf es also so gut wie jede Zusage eines anstehenden Termins.
    ///
    /// Fuer `DeleteAllForTermin` gab es diese Zusicherung laengst (siehe unten). Beide
    /// Wege muessen sie haben, sonst faellt die Luecke wieder genau dort auf, wo niemand
    /// hinsieht.
    [Test]
    public async Task Loescht_eine_Zusage_auch_wenn_zu_ihr_schon_erinnert_wurde()
    {
        var terminId = await NeuerTermin();
        var mitgliedId = await NeuesMitglied();
        var z = await service.Create(terminId, new CreateZusageDto { MitgliedId = mitgliedId });
        db.ZusageErinnerungen.Add(new ZusageErinnerung { TerminZusageId = z.Id, GesendetAm = DateTime.UtcNow });
        await db.SaveChangesAsync();

        await service.Delete(z.Id);

        Assert.Multiple(async () =>
        {
            Assert.That(await db.TerminZusagen.CountAsync(x => x.Id == z.Id), Is.EqualTo(0));
            Assert.That(await db.ZusageErinnerungen.CountAsync(e => e.TerminZusageId == z.Id), Is.EqualTo(0),
                "Die Erinnerung haelt nur fest, dass zu DIESER Zusage erinnert wurde - ohne sie hat sie keinen Gegenstand.");
        });
    }

    /// Und dasselbe **am Dienst vorbei**. Der Test darueber beweist, dass das Repository
    /// die Erinnerung mitnimmt; dieser beweist, dass die DATENBANK es tut - seit v3.1.29
    /// steht die Regel im Schema statt in zwei Repository-Methoden (Befund D-1).
    ///
    /// Das ist genau die Absicherung, die beim Fehler vom 2026-09-16 gefehlt hat: Damals
    /// stand die Aufraeumzeile in einer der beiden Methoden und in der anderen nicht.
    ///
    /// Rohes SQL, nicht EF - EF wuerde die Regel selbst anwenden und damit verdecken, was
    /// die Datenbank tut.
    [Test]
    public async Task Auch_ein_Loeschen_am_Dienst_vorbei_nimmt_die_Erinnerung_mit()
    {
        var terminId = await NeuerTermin();
        var mitgliedId = await NeuesMitglied();
        var z = await service.Create(terminId, new CreateZusageDto { MitgliedId = mitgliedId });
        db.ZusageErinnerungen.Add(new ZusageErinnerung { TerminZusageId = z.Id, GesendetAm = DateTime.UtcNow });
        await db.SaveChangesAsync();

        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"TerminZusage\" WHERE id = {z.Id}");

        Assert.That(await db.ZusageErinnerungen.CountAsync(e => e.TerminZusageId == z.Id), Is.EqualTo(0));
    }

    // zusagen.service.spec.ts, describe("generiere"): "meldet einen unbekannten Termin als nicht gefunden"
    [Test]
    public void Generiere_fuer_unbekannten_Termin_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Generiere(9999, false))!.StatusCode, Is.EqualTo(404));

    // zusagen.service.spec.ts: "legt fuer alle Kandidaten an und meldet die Zaehlwerte"
    [Test]
    public async Task Generiere_legt_fuer_alle_Kandidaten_an()
    {
        var terminId = await NeuerTermin();
        await NeuesMitglied(); await NeuesMitglied(); await NeuesMitglied();

        var ergebnis = await service.Generiere(terminId, false);
        Assert.That(ergebnis, Is.EqualTo(new GeneriereErgebnisDto(3, 0)));
        Assert.That(await db.TerminZusagen.CountAsync(z => z.TerminId == terminId), Is.EqualTo(3));
    }

    // zusagen.service.spec.ts: "zaehlt bereits vorhandene Saetze als solche, statt sie zu ueberschreiben"
    // - zugleich der wichtigste Beleg fuer CreateManyZusagen: ein zweiter Aufruf darf eine
    // bereits gegebene Antwort NICHT zuruecksetzen.
    [Test]
    public async Task Generiere_ueberschreibt_bestehende_Antworten_nicht()
    {
        var terminId = await NeuerTermin();
        var m1 = await NeuesMitglied(); var m2 = await NeuesMitglied();
        await service.Generiere(terminId, false);
        var vorhandene = await service.FindAllForTermin(terminId);
        await service.Update(vorhandene.Single(z => z.MitgliedId == m1).Id, new UpdateZusageDto { Status = ZusageStatus.ZUGESAGT });

        var m3 = await NeuesMitglied();
        var ergebnis = await service.Generiere(terminId, false);

        Assert.That(ergebnis, Is.EqualTo(new GeneriereErgebnisDto(1, 2)));
        var nachher = await service.FindAllForTermin(terminId);
        Assert.That(nachher.Single(z => z.MitgliedId == m1).Status, Is.EqualTo(ZusageStatus.ZUGESAGT));
        Assert.That(nachher.Select(z => z.MitgliedId), Is.EquivalentTo(new[] { m1, m2, m3 }));
    }

    // zusagen.service.spec.ts: "reicht die Einschraenkung auf Spielterminteilnehmer durch"
    // + zusagen.repository.spec.ts, describe("findKandidatenIds").
    [Test]
    public async Task Generiere_mit_Flag_beschraenkt_auf_Spielterminteilnehmer()
    {
        var terminId = await NeuerTermin();
        var teilnehmer = await NeuesMitglied(nimmtAnSpielterminenTeil: true);
        var nichtTeilnehmer = await NeuesMitglied(nimmtAnSpielterminenTeil: false);

        await service.Generiere(terminId, true);

        var zusagen = await service.FindAllForTermin(terminId);
        Assert.That(zusagen.Select(z => z.MitgliedId), Is.EquivalentTo(new[] { teilnehmer }));
        Assert.That(zusagen.Select(z => z.MitgliedId), Does.Not.Contain(nichtTeilnehmer));
    }

    // zusagen.repository.spec.ts: "schliesst Mitglieder mit vergangenem Austrittsdatum aus"
    [Test]
    public async Task Generiere_schliesst_bereits_ausgetretene_Mitglieder_aus()
    {
        var terminId = await NeuerTermin();
        var aktiv = await NeuesMitglied();
        // Feste, von der tatsaechlichen Testlaufzeit unabhaengige Daten (nicht
        // "DateTime.UtcNow.Date.AddDays(-1)"): das Erwartete darf nicht aus demselben
        // Ausdruck stammen wie das Tatsaechliche, sonst beweist der Test nur, dass ein
        // Ausdruck sich selbst gleicht (siehe die zwei Tests unten fuer die eigentliche
        // Europe/Berlin-Regel an der Tagesgrenze).
        var ausgetreten = await NeuesMitglied(austrittsdatum: new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var austrittInZukunft = await NeuesMitglied(austrittsdatum: new DateTime(2099, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        await service.Generiere(terminId, false, jetztUtc: new DateTime(2026, 7, 15, 12, 0, 0, DateTimeKind.Utc));

        var mitgliedIds = (await service.FindAllForTermin(terminId)).Select(z => z.MitgliedId).ToList();
        Assert.That(mitgliedIds, Does.Contain(aktiv));
        Assert.That(mitgliedIds, Does.Contain(austrittInZukunft));
        Assert.That(mitgliedIds, Does.Not.Contain(ausgetreten));
    }

    // Review-Fund (Plan 2/Stapel 4): "heute" muss in Europe/Berlin bestimmt werden, nicht
    // per DateTime.UtcNow.Date. jetztUtc liegt hier auf 2026-07-14T22:30Z - in Berlin
    // (CEST, +2h) bereits 2026-07-15T00:30, also faellt "heute" fuer eine UTC-Datums-
    // Berechnung noch auf den 14., fuer eine korrekte Berlin-Berechnung schon auf den 15.
    // Das Austrittsdatum liegt genau auf dem 14. (Berlin-"gestern") - eine UTC-Berechnung
    // liesse das Mitglied faelschlich noch als Kandidaten durch (14. >= 14.), die korrekte
    // Berlin-Berechnung schliesst es aus (14. < 15.). Dieser Test wurde vor der
    // Berlin-Umrechnung tatsaechlich rot durchlaufen (siehe Stapel-4-Nachbesserungsbericht)
    // und ist damit nicht zirkulaer: er faellt durch, wenn der Code auf
    // DateTime.UtcNow.Date zurueckfaellt.
    [Test]
    public async Task FindKandidatenIds_verwendet_den_Kalendertag_in_Berlin_nicht_UTC()
    {
        var austrittBerlinGestern = new DateTime(2026, 7, 14, 0, 0, 0, DateTimeKind.Utc);
        var mitgliedId = await NeuesMitglied(austrittsdatum: austrittBerlinGestern);
        var jetztInnerhalbDesBerliner_00_02_Uhr_Fensters = new DateTime(2026, 7, 14, 22, 30, 0, DateTimeKind.Utc);

        var kandidaten = await repository.FindKandidatenIds(false, jetztInnerhalbDesBerliner_00_02_Uhr_Fensters);

        Assert.That(kandidaten, Does.Not.Contain(mitgliedId));
    }

    // Gegenprobe zum Test oben mit ansonsten identischem Aufbau: derselbe Austritt "Berlin-
    // heute" (nicht -gestern) bleibt ein gueltiger Kandidat - die Grenze liegt exakt
    // zwischen beiden Tests, nicht irgendwo im Sicherheitsabstand.
    [Test]
    public async Task FindKandidatenIds_laesst_einen_Austritt_am_Berliner_heute_noch_zu()
    {
        var austrittBerlinHeute = new DateTime(2026, 7, 15, 0, 0, 0, DateTimeKind.Utc);
        var mitgliedId = await NeuesMitglied(austrittsdatum: austrittBerlinHeute);
        var jetztInnerhalbDesBerliner_00_02_Uhr_Fensters = new DateTime(2026, 7, 14, 22, 30, 0, DateTimeKind.Utc);

        var kandidaten = await repository.FindKandidatenIds(false, jetztInnerhalbDesBerliner_00_02_Uhr_Fensters);

        Assert.That(kandidaten, Does.Contain(mitgliedId));
    }

    // zusagen.service.spec.ts, describe("findAllForMitglied"): "meldet ein unbekanntes Mitglied als nicht gefunden"
    [Test]
    public void FindAllForMitglied_fuer_unbekanntes_Mitglied_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.FindAllForMitglied(9999))!.StatusCode, Is.EqualTo(404));

    // zusagen.service.spec.ts: "reichert die Zusagen um Termindaten und Anwesenheit an"
    [Test]
    public async Task FindAllForMitglied_reichert_um_Termindaten_und_Anwesenheit_an()
    {
        var mitgliedId = await NeuesMitglied();
        var terminId = await NeuerTermin(new DateTime(2026, 5, 1));
        await service.Create(terminId, new CreateZusageDto { MitgliedId = mitgliedId });
        db.TerminAnwesenheiten.Add(new TerminAnwesenheit { TerminId = terminId, MitgliedId = mitgliedId });
        await db.SaveChangesAsync();

        var ergebnis = await service.FindAllForMitglied(mitgliedId);
        Assert.That(ergebnis, Has.Count.EqualTo(1));
        Assert.That(ergebnis[0].Anwesend, Is.True);
        Assert.That(ergebnis[0].Termin.Bezeichnung, Is.EqualTo("Hochzeit Müller"));
        Assert.That(ergebnis[0].Termin.Terminart, Is.EqualTo("Hochzeit"));
    }

    // zusagen.service.spec.ts, describe("deleteAllForTermin"): "meldet einen unbekannten Termin als nicht gefunden"
    [Test]
    public void DeleteAllForTermin_fuer_unbekannten_Termin_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.DeleteAllForTermin(9999))!.StatusCode, Is.EqualTo(404));

    // Transaktion (Plan 2/Stapel 4): loescht sowohl die Zusagen als auch ihre
    // Erinnerungen (kein Cascade-Pfad) und liefert die Anzahl.
    [Test]
    public async Task DeleteAllForTermin_loescht_Zusagen_und_ihre_Erinnerungen()
    {
        var terminId = await NeuerTermin();
        var m1 = await NeuesMitglied(); var m2 = await NeuesMitglied();
        var z1 = await service.Create(terminId, new CreateZusageDto { MitgliedId = m1 });
        await service.Create(terminId, new CreateZusageDto { MitgliedId = m2 });
        db.ZusageErinnerungen.Add(new ZusageErinnerung { TerminZusageId = z1.Id, GesendetAm = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var geloescht = await service.DeleteAllForTermin(terminId);

        Assert.That(geloescht, Is.EqualTo(2));
        Assert.That(await db.TerminZusagen.CountAsync(z => z.TerminId == terminId), Is.EqualTo(0));
        Assert.That(await db.ZusageErinnerungen.CountAsync(e => e.TerminZusageId == z1.Id), Is.EqualTo(0));
    }
}
