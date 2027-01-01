using Fortissimo.Api.Common;
using Fortissimo.Api.Kunden;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Kunden;

/// <summary>Tests deleting a customer: the block for open appointments, the kept history and the files.</summary>
public class KundenLoeschServiceTests
{
    private Testdatenbank datenbank = null!;
    private FortissimoDbContext db = null!;
    private SpeicherFake speicher = null!;
    private ProtokollFake protokoll = null!;
    private KundenLoeschService service = null!;
    private int terminartId;
    private int kategorieId;
    private int kundeId;

    /// <summary>Creates the test database.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("kundenloeschen");

    /// <summary>Drops the test database.</summary>
    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    /// <summary>Resets the database and creates one customer.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        var art = new Terminart { Wert = "Umzug" };
        var kunde = new Kunde { Name = "Schützenverein Alt" };
        db.AddRange(art, kunde);
        await db.SaveChangesAsync();
        terminartId = art.Id;
        kundeId = kunde.Id;
        kategorieId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "dateikategorien" && w.Wert == "Dokument")).Id;

        speicher = new SpeicherFake();
        protokoll = new ProtokollFake();
        service = new KundenLoeschService(db, speicher, protokoll);
    }

    /// <summary>An open appointment blocks the deletion and is named.</summary>
    /// <param name="status">The open status.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [TestCase(TerminStatus.ANGEFRAGT)]
    [TestCase(TerminStatus.BESTAETIGT)]
    [TestCase(TerminStatus.VERFUEGBARKEIT_WIRD_GEKLAERT)]
    public async Task Ein_offener_Termin_sperrt_das_Loeschen(TerminStatus status)
    {
        var terminId = await NeuerTermin(status, "Stadtfest");

        var vorschau = await service.Vorschau(kundeId);
        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Loesche(kundeId, null))!;

        Assert.Multiple(async () =>
        {
            Assert.That(vorschau.Loeschbar, Is.False);
            Assert.That(vorschau.OffeneTermine.Select(t => t.Id), Is.EqualTo(new[] { terminId }));
            Assert.That(fehler.StatusCode, Is.EqualTo(409));
            Assert.That(fehler.Message, Does.Contain("Stadtfest"));
            Assert.That(await db.Kunden.AnyAsync(k => k.Id == kundeId), Is.True);
        });
    }

    /// <summary>The preview counts appointments by status, documents and performed gigs without invoice.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Die_Vorschau_zaehlt_was_am_Kunden_haengt()
    {
        var mitRechnung = await NeuerTermin(TerminStatus.DURCHGEFUEHRT, preisCent: 100);
        await NeuerTermin(TerminStatus.DURCHGEFUEHRT, preisCent: 100);
        await NeuerTermin(TerminStatus.DURCHGEFUEHRT, preisCent: 0);
        await NeuerTermin(TerminStatus.ABGESCHLOSSEN, preisCent: 100);
        await NeuerTermin(TerminStatus.STORNIERT, preisCent: 100);
        db.Rechnungen.Add(new Rechnung { TerminId = mitRechnung, BruttoCent = 100 });
        db.Spielauftraege.Add(new Spielauftrag { TerminId = mitRechnung });
        await db.SaveChangesAsync();
        await NeueDatei("nur-kunde", ("Kunde", kundeId));

        var vorschau = await service.Vorschau(kundeId);

        Assert.Multiple(() =>
        {
            Assert.That(vorschau.Loeschbar, Is.True);
            Assert.That(vorschau.Durchgefuehrt, Is.EqualTo(3));
            Assert.That(vorschau.Abgeschlossen, Is.EqualTo(1));
            Assert.That(vorschau.Storniert, Is.EqualTo(1));
            Assert.That(vorschau.Rechnungen, Is.EqualTo(1));
            Assert.That(vorschau.Spielauftraege, Is.EqualTo(1));
            Assert.That(vorschau.Dateien, Is.EqualTo(1));
            Assert.That(vorschau.PreisOhneRechnung, Is.EqualTo(1));
        });
    }

    /// <summary>The appointments stay, keep the name as text and lose the link.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Termine_bleiben_und_behalten_den_Namen()
    {
        var terminId = await NeuerTermin(TerminStatus.ABGESCHLOSSEN);

        await service.Loesche(kundeId, "admin@test.local");

        var termin = await db.Termine.AsNoTracking().SingleAsync(t => t.Id == terminId);
        Assert.Multiple(async () =>
        {
            Assert.That(termin.KundeId, Is.Null);
            Assert.That(termin.KundeName, Is.EqualTo("Schützenverein Alt"));
            Assert.That(await db.Kunden.AnyAsync(k => k.Id == kundeId), Is.False);
            Assert.That(protokoll.Infos, Has.Count.EqualTo(1));
        });
    }

    /// <summary>Documents of invoices and contracts move to the appointment instead of being deleted.</summary>
    /// <param name="verknuepft">Whether the document is also linked to the invoice itself.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [TestCase(true)]
    [TestCase(false)]
    public async Task Rechnung_und_Spielauftrag_behalten_ihre_Datei(bool verknuepft)
    {
        var terminId = await NeuerTermin(TerminStatus.DURCHGEFUEHRT, preisCent: 100);
        var rechnungDatei = await NeueDatei("rechnung", ("Kunde", kundeId));
        var auftragDatei = await NeueDatei("auftrag", ("Kunde", kundeId), ("Termin", terminId));
        var rechnung = new Rechnung { TerminId = terminId, BruttoCent = 100, DateianhangId = rechnungDatei };
        var auftrag = new Spielauftrag { TerminId = terminId, DateianhangId = auftragDatei };
        db.AddRange(rechnung, auftrag);
        await db.SaveChangesAsync();
        if (verknuepft)
        {
            db.DateianhangVerknuepfungen.Add(new DateianhangVerknuepfung { DateianhangId = rechnungDatei, EntityType = "Rechnung", EntityId = rechnung.Id });
            await db.SaveChangesAsync();
        }

        await service.Loesche(kundeId, null);

        var links = await db.DateianhangVerknuepfungen.AsNoTracking().ToListAsync();
        Assert.Multiple(async () =>
        {
            Assert.That(await db.Rechnungen.AnyAsync(r => r.Id == rechnung.Id && r.DateianhangId == rechnungDatei), Is.True);
            Assert.That(await db.Spielauftraege.AnyAsync(a => a.Id == auftrag.Id && a.DateianhangId == auftragDatei), Is.True);
            Assert.That(links.Any(v => v.EntityType == "Kunde"), Is.False);
            Assert.That(links.Count(v => v.DateianhangId == rechnungDatei && v.EntityType == "Termin" && v.EntityId == terminId), Is.EqualTo(1));
            Assert.That(links.Count(v => v.DateianhangId == auftragDatei && v.EntityType == "Termin"), Is.EqualTo(1));
            Assert.That(speicher.Objekte.Keys, Is.EquivalentTo(new[] { "rechnung", "auftrag" }));
        });
    }

    /// <summary>A file only on the customer is deleted; a file with further links stays there.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Nur_Dateien_die_allein_am_Kunden_haengen_werden_geloescht()
    {
        var terminId = await NeuerTermin(TerminStatus.STORNIERT);
        var weg = await NeueDatei("weg", ("Kunde", kundeId));
        var bleibt = await NeueDatei("bleibt", ("Kunde", kundeId), ("Termin", terminId));

        Assert.That(await service.DateiIds(kundeId), Is.EqualTo(new[] { weg }));
        await service.Loesche(kundeId, null);

        Assert.Multiple(async () =>
        {
            Assert.That(await db.Dateianhaenge.Select(d => d.Id).ToListAsync(), Is.EqualTo(new[] { bleibt }));
            Assert.That(await db.DateianhangVerknuepfungen.CountAsync(), Is.EqualTo(1));
            Assert.That(speicher.Objekte.Keys, Is.EqualTo(new[] { "bleibt" }));
        });
    }

    /// <summary>Other customers and their appointments stay untouched.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Andere_Kunden_bleiben_unberuehrt()
    {
        var anderer = new Kunde { Name = "Bleibt" };
        db.Kunden.Add(anderer);
        await db.SaveChangesAsync();
        var terminId = await NeuerTermin(TerminStatus.BESTAETIGT, kunde: anderer.Id);

        await service.Loesche(kundeId, null);

        var termin = await db.Termine.AsNoTracking().SingleAsync(t => t.Id == terminId);
        Assert.That((termin.KundeId, termin.KundeName), Is.EqualTo(((int?)anderer.Id, (string?)null)));
    }

    /// <summary>An unknown customer yields 404.</summary>
    [Test]
    public void Unbekannter_Kunde_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Vorschau(999999))!.StatusCode, Is.EqualTo(404));

    private async Task<int> NeuerTermin(TerminStatus status, string bezeichnung = "Auftritt", int? preisCent = null, int? kunde = null)
    {
        var t = new Termin
        {
            Bezeichnung = bezeichnung, Datum = new DateTime(2019, 5, 1, 0, 0, 0, DateTimeKind.Utc),
            TerminartId = terminartId, Status = status, PreisCent = preisCent, KundeId = kunde ?? kundeId,
        };
        db.Termine.Add(t);
        await db.SaveChangesAsync();
        return t.Id;
    }

    private async Task<int> NeueDatei(string schluessel, params (string Typ, int Id)[] verknuepfungen)
    {
        var d = new Dateianhang { Dateiname = schluessel + ".pdf", MimeType = "application/pdf", GroesseBytes = 1, StorageKey = schluessel, KategorieId = kategorieId };
        foreach (var (typ, id) in verknuepfungen)
            d.Verknuepfungen.Add(new DateianhangVerknuepfung { EntityType = typ, EntityId = id });
        db.Dateianhaenge.Add(d);
        await db.SaveChangesAsync();
        speicher.Objekte[schluessel] = ([1], "application/pdf");
        return d.Id;
    }
}
