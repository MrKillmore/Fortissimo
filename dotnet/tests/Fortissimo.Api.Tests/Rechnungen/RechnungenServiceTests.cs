using Fortissimo.Api.Common;
using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Kunden;
using Fortissimo.Api.Pdf;
using Fortissimo.Api.Rechnungen;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Api.Termine;
using Fortissimo.Api.Vereinsdaten;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Rechnungen;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fortissimo.Api.Tests.Rechnungen;

/// Portiert backend/src/rechnungen/rechnungen.service.spec.ts (dort mit gemocktem Prisma) -
/// hier gegen eine echte Datenbank, echtem PdfService/DateianhaengeService (mit SpeicherFake),
/// analog zu KundenpostServiceTests. Die Steuerarithmetik selbst ist bereits vollstaendig
/// ueber SteuerTests bewiesen; hier geht es um den Zusammenhang: welcher Satz greift, wo
/// landet das PDF, was aendert Update tatsaechlich.
public class RechnungenServiceTests
{
    private FortissimoDbContext db = null!;
    private SpeicherFake speicher = null!;
    private RechnungenRepository repository = null!;
    private RechnungenService service = null!;
    private DateianhaengeService dateianhaengeDienst = null!;
    private int terminartId;
    private const int AdminUserId = 1;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("rechnungen");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        terminartId = (await db.Terminarten.SingleAsync(t => t.Wert == "Hochzeit")).Id;

        speicher = new SpeicherFake();
        var konfig = TestKonfiguration.Mit();
        var dateianhaenge = new DateianhaengeService(new DateianhaengeRepository(db), speicher, konfig, db);
        dateianhaengeDienst = dateianhaenge;
        var vereinsdaten = new VereinsdatenService(new VereinsdatenRepository(db), konfig, dateianhaenge, NullLogger<VereinsdatenService>.Instance);
        repository = new RechnungenRepository(db);
        service = new RechnungenService(repository, new TermineRepository(db), new KundenRepository(db), new PdfService(), vereinsdaten, dateianhaenge, new TerminAbschlussService(db), db);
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

    private async Task<Termin> NeuerTermin(int? preisCent, int? kundeId, string bezeichnung = "Hochzeit Schmidt")
    {
        var t = new Termin { Bezeichnung = bezeichnung, Datum = new DateTime(2027, 1, 1), TerminartId = terminartId, PreisCent = preisCent, KundeId = kundeId };
        db.Termine.Add(t);
        await db.SaveChangesAsync();
        return t;
    }

    [Test]
    public async Task Wirft_BadRequest_wenn_der_Termin_keinen_Preis_hat()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(0, kunde.Id);
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Create(termin.Id, AdminUserId));
        Assert.That(fehler!.StatusCode, Is.EqualTo(400));
    }

    [Test]
    public async Task Wirft_NotFound_statt_500_wenn_die_Dateikategorie_Rechnung_fehlt()
    {
        // Review-Fund (Plan 2/Gesamtreview): "Rechnung" ist unter /stammdaten fuer die
        // Verwaltung editierbar - fehlt der Wert, darf das kein blankes 500 geben (das
        // vorherige SingleAsync() liess eine InvalidOperationException entkommen, die
        // Common/DatenbankFehler.cs nicht kennt), siehe Common/Dateikategorie.cs.
        var rechnungKategorie = await db.StammdatenWerte.Include(w => w.Kategorie)
            .SingleAsync(w => w.Kategorie.Key == "dateikategorien" && w.Wert == "Rechnung");
        db.StammdatenWerte.Remove(rechnungKategorie);
        await db.SaveChangesAsync();

        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Create(termin.Id, AdminUserId));
        Assert.That(fehler!.StatusCode, Is.EqualTo(404));
    }

    [Test]
    public async Task Wirft_Conflict_wenn_bereits_eine_Rechnung_existiert()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        await service.Create(termin.Id, AdminUserId);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Create(termin.Id, AdminUserId));
        Assert.That(fehler!.StatusCode, Is.EqualTo(409));
    }

    /// Die GEGENRICHTUNG, und das war der gemeldete Fehler: Wird die Datei im Dateibrowser
    /// geloescht, muss die Rechnung mitgehen. Vorher setzte die Datenbank nur
    /// `dateianhangId` auf null (`OnDelete: SetNull`), der Datensatz blieb samt Status am
    /// Termin stehen - und weil je Termin nur EINE Rechnung moeglich ist, liess sich nie
    /// wieder eine erzeugen (Nutzer am 2026-09-17).
    [Test]
    public async Task Wird_die_Datei_geloescht_geht_die_Rechnung_mit_und_eine_neue_ist_moeglich()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        var rechnung = await service.Create(termin.Id, AdminUserId);

        await dateianhaengeDienst.Delete(rechnung.DateianhangId!.Value);

        Assert.Multiple(async () =>
        {
            Assert.That(await db.Rechnungen.AnyAsync(r => r.Id == rechnung.Id), Is.False,
                "die Rechnung darf nicht ohne ihr Dokument zurueckbleiben");
            Assert.That(await db.Rechnungen.AnyAsync(r => r.TerminId == termin.Id), Is.False);
        });

        // Und der Platz am Termin ist wieder frei.
        var neue = await service.Create(termin.Id, AdminUserId);
        Assert.That(neue.Id, Is.Not.EqualTo(rechnung.Id));
    }

    /// Eine unbekannte Rechnung meldet 404 mit dem ueblichen Satz - und das war bis
    /// v3.1.32 der einzige der sechs Update-Pfade aus Befund B4 **ohne** Test. Genau dort
    /// die Existenzpruefung zu entfernen, waere ein blinder Umbau gewesen.
    [Test]
    public void Eine_unbekannte_Rechnung_meldet_404()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(
            () => service.Update(999999, new UpdateRechnungDto { Status = Feld<RechnungStatus?>.Mit(RechnungStatus.BEZAHLT) }));

        Assert.Multiple(() =>
        {
            Assert.That(fehler!.StatusCode, Is.EqualTo(404));
            Assert.That(fehler.Message, Is.EqualTo("Rechnung 999999 existiert nicht"));
        });
    }

    /// Dasselbe eine Schicht tiefer: **am Dienst vorbei**, direkt in der Datenbank.
    ///
    /// Der Test oben beweist, dass `DateianhaengeService.Delete` die Rechnung mitnimmt -
    /// aber er beweist nichts ueber jeden ANDEREN Weg zu einer Datei: ein zweiter Dienst,
    /// ein Wartungsskript, `psql`. Bis v3.1.27 stand im Schema `ON DELETE SET NULL`, und
    /// auf diesem Weg wurde der alte Fehler wieder aufgemacht: Rechnung ohne Anhang, Status
    /// am Termin, Platz dauerhaft besetzt. Seither ist es `CASCADE` (Befund D-2).
    ///
    /// Die Loeschung laeuft ueber rohes SQL, nicht ueber EF: EF wuerde die Regel selbst
    /// anwenden und damit genau das verdecken, was hier geprueft werden soll.
    [Test]
    public async Task Auch_ein_Loeschen_am_Dienst_vorbei_nimmt_die_Rechnung_mit()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        var rechnung = await service.Create(termin.Id, AdminUserId);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM \"Dateianhang\" WHERE id = {rechnung.DateianhangId!.Value}");

        Assert.That(await db.Rechnungen.AnyAsync(r => r.Id == rechnung.Id), Is.False,
            "die Datenbank selbst muss die Rechnung mitnehmen, nicht nur der Dienst");
    }

    /// Der Kern der Sache: Nach dem Loeschen laesst sich wieder eine erzeugen. Vorher blieb
    /// der Datensatz samt Status am Termin stehen, und weil je Termin nur EINE Rechnung
    /// moeglich ist, war der Platz dauerhaft besetzt (Nutzer am 2026-09-17).
    [Test]
    public async Task Nach_dem_Loeschen_laesst_sich_wieder_eine_Rechnung_erzeugen()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        var erste = await service.Create(termin.Id, AdminUserId);

        await service.Delete(erste.Id);

        var zweite = await service.Create(termin.Id, AdminUserId);
        Assert.That(zweite.Id, Is.Not.EqualTo(erste.Id));
    }

    /// Das Loeschen nimmt das erzeugte PDF mit - ausdrueckliche Entscheidung des Nutzers
    /// ("wenn die ueber den Termin geloescht wird, muss auch die Datei weg").
    [Test]
    public async Task Das_Loeschen_nimmt_das_PDF_mit()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        var rechnung = await service.Create(termin.Id, AdminUserId);
        Assert.That(rechnung.DateianhangId, Is.Not.Null, "die Rechnung sollte ein PDF haben");

        await service.Delete(rechnung.Id);

        Assert.That(await db.Dateianhaenge.AnyAsync(d => d.Id == rechnung.DateianhangId), Is.False);
    }

    [Test]
    public async Task Rechnet_die_Steuer_aus_dem_Terminpreis_heraus_mit_dem_Satz_aus_den_Vereinsdaten()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);

        var rechnung = await service.Create(termin.Id, AdminUserId);

        // Vereinsdaten-Default: 7 % (siehe VereinsdatenRepository.Erstelle). 100,00 EUR
        // brutto bei 7 % => 6,54 EUR Steuer (siehe SteuerTests).
        Assert.That(rechnung.BruttoCent, Is.EqualTo(10000));
        Assert.That(rechnung.SteuersatzProzent, Is.EqualTo(7));
        Assert.That(rechnung.SteuerbetragCent, Is.EqualTo(654));
    }

    [Test]
    public async Task Weist_beim_Kleinunternehmer_keine_Steuer_aus()
    {
        db.Vereinsdaten.Add(new Fortissimo.Data.Entitaeten.Vereinsdaten { Id = 1, Name = "Verein", Kleinunternehmer = true, AktualisiertAm = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        var rechnung = await service.Create(termin.Id, AdminUserId);

        Assert.That(rechnung.SteuersatzProzent, Is.EqualTo(0));
        Assert.That(rechnung.SteuerbetragCent, Is.EqualTo(0));
    }

    [Test]
    public async Task Nimmt_einen_abweichend_konfigurierten_Steuersatz_aus_den_Vereinsdaten()
    {
        // Ohne diesen Test wuerde eine Implementierung, die 7 % hartkodiert statt
        // Vereinsdaten.UmsatzsteuerProzent zu lesen, unbemerkt bleiben - beide anderen Tests
        // nutzen entweder den Entitaets-Default (7) oder den Kleinunternehmer-Zweig (0).
        // Siehe rechnungen.service.spec.ts: "nimmt den Steuersatz aus den Vereinsdaten".
        db.Vereinsdaten.Add(new Fortissimo.Data.Entitaeten.Vereinsdaten { Id = 1, Name = "Verein", UmsatzsteuerProzent = 19, AktualisiertAm = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        var rechnung = await service.Create(termin.Id, AdminUserId);

        Assert.That(rechnung.SteuersatzProzent, Is.EqualTo(19));
        Assert.That(rechnung.SteuerbetragCent, Is.EqualTo(1597));
    }

    [Test]
    public async Task Legt_das_Pdf_in_der_Kundenakte_ab_und_merkt_es_sich_an_der_Rechnung()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id, "Hochzeit Schmidt");

        var rechnung = await service.Create(termin.Id, AdminUserId);

        Assert.That(rechnung.DateianhangId, Is.Not.Null);
        var anhang = await db.Dateianhaenge.SingleAsync(a => a.Id == rechnung.DateianhangId);
        // Seit v3.1.0 haengt das PDF an BEIDEN: in der Kundenakte UND am Vorgang. Vorher
        // war es ein Entweder-oder, und die Wahl fiel auf den Kunden.
        var verknuepfungen = await db.DateianhangVerknuepfungen.Where(v => v.DateianhangId == anhang.Id).ToListAsync();
        Assert.That(verknuepfungen.Select(v => (v.EntityType, v.EntityId)), Is.EquivalentTo(new[]
        {
            ("Kunde", kunde.Id),
            ("Rechnung", rechnung.Id),
        }));
        Assert.That(anhang.Dateiname, Is.EqualTo($"Rechnung {rechnung.Id} - 2027-01-01 - Hochzeit Schmidt.pdf"));
        Assert.That(anhang.MimeType, Is.EqualTo("application/pdf"));

        // Ein PDF ist Bytes: die abgelegte Datei ist tatsaechlich ein gueltiges PDF.
        var bytes = speicher.Objekte[anhang.StorageKey].Inhalt;
        Assert.That(System.Text.Encoding.ASCII.GetString(bytes, 0, 4), Is.EqualTo("%PDF"));
    }

    [Test]
    public void Wirft_NotFound_beim_Aendern_einer_nicht_existierenden_Rechnung()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, new UpdateRechnungDto()));
        Assert.That(fehler!.StatusCode, Is.EqualTo(404));
    }

    [Test]
    public async Task Berechnet_SteuerbetragCent_neu_wenn_der_Betrag_geaendert_wird()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        var rechnung = await service.Create(termin.Id, AdminUserId);

        var aktualisiert = await service.Update(rechnung.Id, new UpdateRechnungDto { BruttoCent = Feld<int?>.Mit(20000) });

        Assert.That(aktualisiert.BruttoCent, Is.EqualTo(20000));
        Assert.That(aktualisiert.SteuersatzProzent, Is.EqualTo(7));
        Assert.That(aktualisiert.SteuerbetragCent, Is.EqualTo(1308));
    }

    [Test]
    public async Task Berechnet_SteuerbetragCent_NICHT_neu_wenn_nur_der_Zahlungsstatus_geaendert_wird()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        var rechnung = await service.Create(termin.Id, AdminUserId);
        var vorherigerSteuerbetrag = rechnung.SteuerbetragCent;

        var aktualisiert = await service.Update(rechnung.Id, new UpdateRechnungDto { Status = Feld<RechnungStatus?>.Mit(RechnungStatus.BEZAHLT) });

        Assert.That(aktualisiert.Status, Is.EqualTo(RechnungStatus.BEZAHLT));
        Assert.That(aktualisiert.SteuerbetragCent, Is.EqualTo(vorherigerSteuerbetrag));
    }

    [Test]
    public async Task Ein_gesetztes_Zahlungsart_Feld_auf_null_loescht_die_Spalte()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(10000, kunde.Id);
        var rechnung = await service.Create(termin.Id, AdminUserId);
        await service.Update(rechnung.Id, new UpdateRechnungDto { Zahlungsart = Feld<Zahlungsart?>.Mit(Zahlungsart.BAR) });

        var geloescht = await service.Update(rechnung.Id, new UpdateRechnungDto { Zahlungsart = Feld<Zahlungsart?>.Mit(null) });

        Assert.That(geloescht.Zahlungsart, Is.Null);
    }

    // --- Rechnungsnummer (v3.1.15) ----------------------------------------------------
    //
    // Bis dahin stand auf dem Dokument `rechnung.Id` - der laufende Datenbankschlüssel über
    // ALLE Rechnungen hinweg. Er sagte nichts über den Termin aus, zu dem die Rechnung
    // gehört. Der Nutzer am 2026-09-16: „rechnungsnummer = <TerminId><anzahl rg zu termin>".

    /// **Der Kern:** Termin-Id, dann dreistellig die laufende Nummer zu diesem Termin.
    ///
    /// SABOTAGE: In `RechnungenRepository.NaechsteRechnungsnummer` das `:D3` weglassen -
    /// dann steht „12341" statt „1234001" da.
    [Test]
    public async Task Die_Rechnungsnummer_setzt_sich_aus_Termin_und_laufender_Nummer_zusammen()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(50000, kunde.Id);

        var rechnung = await service.Create(termin.Id, 1);

        Assert.That(rechnung.Rechnungsnummer, Is.EqualTo($"{termin.Id}001"));
    }

    /// Die Nummer wird **gespeichert**, nicht bei jedem Zugriff neu berechnet. Eine aus dem
    /// Bestand abgeleitete Nummer verschöbe sich, sobald anderswo etwas gelöscht wird - und
    /// eine Rechnungsnummer muss unveränderlich sein (§14 UStG).
    ///
    /// SABOTAGE: `Rechnungsnummer` in `RechnungenRepository.Create` nicht setzen - dann
    /// steht in der Datenbank NULL.
    [Test]
    public async Task Die_Nummer_steht_in_der_Datenbank_und_nicht_nur_im_Dokument()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(50000, kunde.Id);

        var rechnung = await service.Create(termin.Id, 1);

        var ausDerDatenbank = await db.Rechnungen.AsNoTracking().SingleAsync(r => r.Id == rechnung.Id);
        Assert.That(ausDerDatenbank.Rechnungsnummer, Is.EqualTo($"{termin.Id}001"));
    }

    /// Zwei Rechnungen zu VERSCHIEDENEN Terminen tragen verschiedene Nummern - und zwar
    /// jede die ihres Termins, nicht eine fortlaufende über alles.
    [Test]
    public async Task Zwei_Termine_ergeben_zwei_verschiedene_Nummern()
    {
        var kunde = await NeuerKunde();
        var ersterTermin = await NeuerTermin(50000, kunde.Id);
        var zweiterTermin = await NeuerTermin(30000, kunde.Id, "Stadtfest");

        var erste = await service.Create(ersterTermin.Id, 1);
        var zweite = await service.Create(zweiterTermin.Id, 1);

        Assert.Multiple(() =>
        {
            Assert.That(erste.Rechnungsnummer, Is.EqualTo($"{ersterTermin.Id}001"));
            Assert.That(zweite.Rechnungsnummer, Is.EqualTo($"{zweiterTermin.Id}001"));
            Assert.That(erste.Rechnungsnummer, Is.Not.EqualTo(zweite.Rechnungsnummer));
        });
    }

    /// Die führenden Nullen sind nicht Kosmetik: Ohne sie ergäben Termin 1234/Rechnung 11
    /// und Termin 12341/Rechnung 1 beide „123411". Dreistellig bleibt die Nummer
    /// eindeutig zerlegbar - die letzten drei Stellen sind immer die laufende Nummer.
    [Test]
    public async Task Die_laufende_Nummer_ist_dreistellig_aufgefuellt()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(50000, kunde.Id);

        var rechnung = await service.Create(termin.Id, 1);

        Assert.That(rechnung.Rechnungsnummer![^3..], Is.EqualTo("001"),
            "die letzten drei Stellen sind die laufende Nummer");
    }

    /// Und die Nummer steht auch tatsächlich auf dem Dokument - nicht nur im Datensatz.
    [Test]
    public async Task Die_Nummer_steht_auf_dem_erzeugten_PDF()
    {
        var kunde = await NeuerKunde();
        var termin = await NeuerTermin(50000, kunde.Id);

        var rechnung = await service.Create(termin.Id, 1);

        var pdf = speicher.Objekte.Values.Last().Inhalt;
        using var doc = UglyToad.PdfPig.PdfDocument.Open(pdf);
        var text = string.Join(" ", doc.GetPages().Select(s => s.Text));
        Assert.That(text, Does.Contain(rechnung.Rechnungsnummer!));
    }

}
