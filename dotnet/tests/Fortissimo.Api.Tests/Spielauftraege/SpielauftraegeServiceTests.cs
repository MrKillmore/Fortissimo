using Fortissimo.Api.Common;
using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Kunden;
using Fortissimo.Api.Pdf;
using Fortissimo.Api.Spielauftraege;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Api.Termine;
using Fortissimo.Api.Vereinsdaten;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fortissimo.Api.Tests.Spielauftraege;

/// Portiert backend/src/spielauftraege/spielauftraege.service.spec.ts gegen eine echte
/// Datenbank (siehe RechnungenServiceTests fuer dieselbe Herangehensweise).
public class SpielauftraegeServiceTests
{
    private FortissimoDbContext db = null!;
    private SpeicherFake speicher = null!;
    private SpielauftraegeRepository repository = null!;
    private SpielauftraegeService service = null!;
    private TermineRepository termineRepository = null!;
    private int terminartId;
    private const int AdminUserId = 1;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("spielauftraege");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        terminartId = (await db.Terminarten.SingleAsync(t => t.Wert == "Hochzeit")).Id;

        speicher = new SpeicherFake();
        var konfig = TestKonfiguration.Mit();
        var dateianhaenge = new DateianhaengeService(new DateianhaengeRepository(db), speicher, konfig, db);
        var vereinsdaten = new VereinsdatenService(new VereinsdatenRepository(db), konfig, dateianhaenge, NullLogger<VereinsdatenService>.Instance);
        repository = new SpielauftraegeRepository(db);
        termineRepository = new TermineRepository(db);
        service = new SpielauftraegeService(repository, termineRepository, new KundenRepository(db), new PdfService(), vereinsdaten, dateianhaenge, db);
        PdfSchriften.Registrieren();
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    private async Task<Kunde> NeuerKunde()
    {
        var k = new Kunde { Name = "Kunde X" };
        db.Kunden.Add(k);
        await db.SaveChangesAsync();
        return k;
    }

    private async Task<Termin> NeuerTermin(int? preisCent, int? kundeId, string bezeichnung = "Hochzeit Schmidt", TerminStatus status = TerminStatus.ANGEFRAGT)
    {
        var t = new Termin { Bezeichnung = bezeichnung, Datum = new DateTime(2027, 1, 1), TerminartId = terminartId, PreisCent = preisCent, KundeId = kundeId, Status = status };
        db.Termine.Add(t);
        await db.SaveChangesAsync();
        return t;
    }

    /// Nach dem Loeschen laesst sich wieder einer erzeugen - vorher blieb der Datensatz
    /// samt Status am Termin stehen und der Platz war dauerhaft besetzt (je Termin ist nur
    /// EIN Spielauftrag moeglich, Nutzer am 2026-09-17).
    [Test]
    public async Task Nach_dem_Loeschen_laesst_sich_wieder_ein_Spielauftrag_erzeugen()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        var erster = await service.Create(termin.Id, AdminUserId);

        await service.Delete(erster.Id);

        var zweiter = await service.Create(termin.Id, AdminUserId);
        Assert.That(zweiter.Id, Is.Not.EqualTo(erster.Id));
    }

    [Test]
    public async Task Wirft_NotFound_wenn_der_Termin_nicht_existiert()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Create(9999, AdminUserId));
        Assert.That(fehler!.StatusCode, Is.EqualTo(404));
    }

    [Test]
    public async Task Wirft_BadRequest_wenn_der_Termin_keinen_Preis_hat()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(null, kunde.Id);
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Create(termin.Id, AdminUserId));
        Assert.That(fehler!.StatusCode, Is.EqualTo(400));
    }

    [Test]
    public async Task Wirft_BadRequest_wenn_der_Termin_keinen_Kunden_hat()
    {
        var termin = await NeuerTermin(10000, null);
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Create(termin.Id, AdminUserId));
        Assert.That(fehler!.StatusCode, Is.EqualTo(400));
    }

    [Test]
    public async Task Erzeugt_einen_Spielauftrag_wenn_der_Termin_explizit_kostenlos_ist()
    {
        // Anders als bei der Rechnung (RechnungenServiceTests): PreisCent 0 ist explizit
        // gesetzt, kein fehlender Preis - ein kostenloser Auftritt bekommt trotzdem einen Vertrag.
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(0, kunde.Id, "Benefizkonzert");

        var spielauftrag = await service.Create(termin.Id, AdminUserId);

        Assert.That(spielauftrag.TerminId, Is.EqualTo(termin.Id));
        Assert.That(spielauftrag.DateianhangId, Is.Not.Null);
    }

    /// Die Loeschregel liegt im Schema, nicht nur im Dienst - **am Dienst vorbei** geprueft.
    ///
    /// Bis v3.1.27 stand dort `ON DELETE SET NULL`. Wer eine Datei auf einem anderen Weg
    /// loeschte als ueber `DateianhaengeService` - ein zweiter Dienst, ein Wartungsskript,
    /// `psql` -, hinterliess einen Spielauftrag ohne Vertrag, dessen Status am Termin stehen
    /// blieb; und weil je Termin nur EINER moeglich ist, war der Platz dauerhaft besetzt
    /// (Befund D-2, derselbe Fehler, den der Nutzer am 2026-09-17 gemeldet hat).
    ///
    /// Rohes SQL, nicht EF: EF wuerde die Regel selbst anwenden und damit verdecken, was
    /// die Datenbank tut.
    [Test]
    public async Task Auch_ein_Loeschen_am_Dienst_vorbei_nimmt_den_Spielauftrag_mit()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        var spielauftrag = await service.Create(termin.Id, AdminUserId);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM \"Dateianhang\" WHERE id = {spielauftrag.DateianhangId!.Value}");

        Assert.That(await db.Spielauftraege.AnyAsync(a => a.Id == spielauftrag.Id), Is.False,
            "die Datenbank selbst muss den Spielauftrag mitnehmen, nicht nur der Dienst");
    }

    [Test]
    public async Task Wirft_NotFound_statt_500_wenn_die_Dateikategorie_Dokument_fehlt()
    {
        // Review-Fund (Plan 2/Gesamtreview): "Dokument" ist unter /stammdaten fuer die
        // Verwaltung editierbar - fehlt der Wert, darf das kein blankes 500 geben (das
        // vorherige SingleAsync() liess eine InvalidOperationException entkommen, die
        // Common/DatenbankFehler.cs nicht kennt), siehe Common/Dateikategorie.cs.
        var dokument = await db.StammdatenWerte.Include(w => w.Kategorie)
            .SingleAsync(w => w.Kategorie.Key == "dateikategorien" && w.Wert == "Dokument");
        db.StammdatenWerte.Remove(dokument);
        await db.SaveChangesAsync();

        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Create(termin.Id, AdminUserId));
        Assert.That(fehler!.StatusCode, Is.EqualTo(404));
    }

    [Test]
    public async Task Wirft_Conflict_wenn_bereits_ein_Spielauftrag_existiert()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        await service.Create(termin.Id, AdminUserId);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Create(termin.Id, AdminUserId));
        Assert.That(fehler!.StatusCode, Is.EqualTo(409));
    }

    [Test]
    public async Task Legt_das_Pdf_in_der_Kundenakte_ab_und_merkt_es_sich_am_Spielauftrag()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id, "Hochzeit Schmidt");

        var spielauftrag = await service.Create(termin.Id, AdminUserId);

        Assert.That(spielauftrag.DateianhangId, Is.Not.Null);
        var anhang = await db.Dateianhaenge.SingleAsync(a => a.Id == spielauftrag.DateianhangId);
        // Seit v3.1.0 haengt das PDF an BEIDEN: in der Kundenakte UND am Vorgang. Vorher
        // war es ein Entweder-oder, und die Wahl fiel auf den Kunden.
        var verknuepfungen = await db.DateianhangVerknuepfungen.Where(v => v.DateianhangId == anhang.Id).ToListAsync();
        Assert.That(verknuepfungen.Select(v => (v.EntityType, v.EntityId)), Is.EquivalentTo(new[]
        {
            ("Kunde", kunde.Id),
            ("Spielauftrag", spielauftrag.Id),
        }));
        Assert.That(anhang.Dateiname, Is.EqualTo($"Spielauftrag {spielauftrag.Id} - 2027-01-01 - Hochzeit Schmidt.pdf"));

        var bytes = speicher.Objekte[anhang.StorageKey].Inhalt;
        Assert.That(System.Text.Encoding.ASCII.GetString(bytes, 0, 4), Is.EqualTo("%PDF"));
    }

    [Test]
    public void Wirft_NotFound_beim_Status_Update_eines_nicht_existierenden_Spielauftrags()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.UpdateStatus(9999, SpielauftragStatus.VERSENDET));
        Assert.That(fehler!.StatusCode, Is.EqualTo(404));
    }

    [Test]
    public async Task Setzt_Termin_Status_auf_BESTAETIGT_wenn_Spielauftrag_UNTERSCHRIEBEN_wird_und_Termin_noch_ANGEFRAGT_ist()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id, status: TerminStatus.ANGEFRAGT);
        var spielauftrag = await service.Create(termin.Id, AdminUserId);

        await service.UpdateStatus(spielauftrag.Id, SpielauftragStatus.UNTERSCHRIEBEN);

        var aktualisierterTermin = await termineRepository.FindById(termin.Id);
        Assert.That(aktualisierterTermin!.Status, Is.EqualTo(TerminStatus.BESTAETIGT));
    }

    [Test]
    public async Task Laesst_Termin_Status_unveraendert_wenn_er_bereits_DURCHGEFUEHRT_ist()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id, status: TerminStatus.DURCHGEFUEHRT);
        var spielauftrag = await service.Create(termin.Id, AdminUserId);

        await service.UpdateStatus(spielauftrag.Id, SpielauftragStatus.UNTERSCHRIEBEN);

        var aktualisierterTermin = await termineRepository.FindById(termin.Id);
        Assert.That(aktualisierterTermin!.Status, Is.EqualTo(TerminStatus.DURCHGEFUEHRT));
    }
}
