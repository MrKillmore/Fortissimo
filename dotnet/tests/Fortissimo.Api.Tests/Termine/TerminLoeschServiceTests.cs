using Fortissimo.Api.Common;
using Fortissimo.Api.Termine;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Termine;

/// <summary>
/// Prüft das Löschen eines Termins: die Sperren (Rechnung, abgeschlossen), die Kaskade über die abhängigen Daten
/// und den Umgang mit Dateien.
/// </summary>
public class TerminLoeschServiceTests
{
    private Testdatenbank datenbank = null!;
    private FortissimoDbContext db = null!;
    private SpeicherFake speicher = null!;
    private ProtokollFake protokoll = null!;
    private TerminLoeschService service = null!;
    private int terminartId;
    private int mitgliedId;
    private int kategorieId;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("terminloeschen");

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        var art = new Terminart { Wert = "Umzug" };
        db.Terminarten.Add(art);
        var statusId = (await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").FirstAsync()).Id;
        var mitglied = new Mitglied { Vorname = "Zora", Nachname = "Zett", MitgliedsstatusId = statusId };
        db.Mitglieder.Add(mitglied);
        await db.SaveChangesAsync();
        terminartId = art.Id;
        mitgliedId = mitglied.Id;
        kategorieId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "dateikategorien" && w.Wert == "Dokument")).Id;

        speicher = new SpeicherFake();
        protokoll = new ProtokollFake();
        service = new TerminLoeschService(db, speicher, protokoll);
    }

    private async Task<int> NeuerTermin(TerminStatus status = TerminStatus.BESTAETIGT, string bezeichnung = "Falsch erfasst")
    {
        var t = new Termin { Bezeichnung = bezeichnung, Datum = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc), TerminartId = terminartId, Status = status };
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

    /// <summary>Alles, was am Termin hängt, verschwindet mit ihm, in einem Zug.</summary>
    [Test]
    public async Task Loescht_den_Termin_samt_Zusagen_Anwesenheiten_und_Mindestbesetzung()
    {
        var id = await NeuerTermin();
        var typ = new Instrumententyp { Wert = "Piccolo" };
        db.Instrumententypen.Add(typ);
        await db.SaveChangesAsync();
        var zusage = new TerminZusage { TerminId = id, MitgliedId = mitgliedId, Uuid = Guid.NewGuid().ToString() };
        db.TerminZusagen.Add(zusage);
        await db.SaveChangesAsync();
        db.ZusageErinnerungen.Add(new ZusageErinnerung { TerminZusageId = zusage.Id, GesendetAm = DateTime.UtcNow });
        db.TerminAnwesenheiten.Add(new TerminAnwesenheit { TerminId = id, MitgliedId = mitgliedId });
        db.TerminMindestbesetzungen.Add(new TerminMindestbesetzung { TerminId = id, InstrumententypId = typ.Id, Stimme = 1, Anzahl = 2 });
        await db.SaveChangesAsync();

        await service.Loesche(id, "admin@test.local");

        Assert.Multiple(async () =>
        {
            Assert.That(await db.Termine.AnyAsync(t => t.Id == id), Is.False);
            Assert.That(await db.TerminZusagen.AnyAsync(z => z.TerminId == id), Is.False);
            Assert.That(await db.ZusageErinnerungen.AnyAsync(), Is.False);
            Assert.That(await db.TerminAnwesenheiten.AnyAsync(a => a.TerminId == id), Is.False);
            Assert.That(await db.TerminMindestbesetzungen.AnyAsync(m => m.TerminId == id), Is.False);
            Assert.That(await db.Mitglieder.AnyAsync(m => m.Id == mitgliedId), Is.True, "Das Mitglied bleibt");
        });
    }

    /// <summary>Andere Termine bleiben unberührt.</summary>
    [Test]
    public async Task Andere_Termine_und_ihre_Zusagen_bleiben()
    {
        var weg = await NeuerTermin(bezeichnung: "Weg");
        var bleibt = await NeuerTermin(bezeichnung: "Bleibt");
        db.TerminZusagen.AddRange(
            new TerminZusage { TerminId = weg, MitgliedId = mitgliedId, Uuid = Guid.NewGuid().ToString() },
            new TerminZusage { TerminId = bleibt, MitgliedId = mitgliedId, Uuid = Guid.NewGuid().ToString() });
        await db.SaveChangesAsync();

        await service.Loesche(weg, null);

        Assert.That(await db.TerminZusagen.CountAsync(z => z.TerminId == bleibt), Is.EqualTo(1));
        Assert.That(await db.Termine.AnyAsync(t => t.Id == bleibt), Is.True);
    }

    /// <summary>Eine Rechnung sperrt das Löschen und nennt die Rechnungsnummer; es bleibt alles stehen.</summary>
    [Test]
    public async Task Eine_Rechnung_sperrt_das_Loeschen()
    {
        var id = await NeuerTermin(TerminStatus.DURCHGEFUEHRT);
        db.Rechnungen.Add(new Rechnung { TerminId = id, BruttoCent = 100, SteuersatzProzent = 7, SteuerbetragCent = 7, Status = RechnungStatus.OFFEN, Rechnungsnummer = "3778001" });
        await db.SaveChangesAsync();

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Loesche(id, null));

        Assert.Multiple(async () =>
        {
            Assert.That(fehler!.StatusCode, Is.EqualTo(409));
            Assert.That(fehler.Message, Does.Contain("3778001"));
            Assert.That(await db.Termine.AnyAsync(t => t.Id == id), Is.True);
        });
    }

    /// <summary>Auch eine stornierte oder bezahlte Rechnung sperrt: Es zählt, dass es eine gibt.</summary>
    [TestCase(RechnungStatus.BEZAHLT)]
    [TestCase(RechnungStatus.STORNIERT)]
    public async Task Jede_Rechnung_sperrt_unabhaengig_von_ihrem_Status(RechnungStatus status)
    {
        var id = await NeuerTermin();
        db.Rechnungen.Add(new Rechnung { TerminId = id, BruttoCent = 100, SteuersatzProzent = 7, SteuerbetragCent = 7, Status = status });
        await db.SaveChangesAsync();

        Assert.ThrowsAsync<HttpFehler>(() => service.Loesche(id, null));
    }

    /// <summary>Ein abgeschlossener Termin lässt sich nicht löschen, auch ohne Rechnung.</summary>
    [Test]
    public async Task Ein_abgeschlossener_Termin_ohne_Rechnung_ist_gesperrt()
    {
        var id = await NeuerTermin(TerminStatus.ABGESCHLOSSEN);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Loesche(id, null));

        Assert.That(fehler!.StatusCode, Is.EqualTo(409));
        Assert.That(await db.Termine.AnyAsync(t => t.Id == id), Is.True);
    }

    /// <summary>Wird der Status von „abgeschlossen“ zurückgenommen und gibt es keine Rechnung, geht das Löschen.</summary>
    [Test]
    public async Task Nach_dem_Zuruecksetzen_des_Status_ist_Loeschen_ohne_Rechnung_moeglich()
    {
        var id = await NeuerTermin(TerminStatus.ABGESCHLOSSEN);
        await db.Termine.Where(t => t.Id == id).ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TerminStatus.DURCHGEFUEHRT));

        await service.Loesche(id, null);

        Assert.That(await db.Termine.AnyAsync(t => t.Id == id), Is.False);
    }

    /// <summary>Alle übrigen Status lassen sich löschen, wenn keine Rechnung da ist.</summary>
    [TestCase(TerminStatus.ANGEFRAGT)]
    [TestCase(TerminStatus.VERFUEGBARKEIT_WIRD_GEKLAERT)]
    [TestCase(TerminStatus.BESTAETIGT)]
    [TestCase(TerminStatus.DURCHGEFUEHRT)]
    [TestCase(TerminStatus.STORNIERT)]
    public async Task Alle_anderen_Status_sind_ohne_Rechnung_loeschbar(TerminStatus status)
    {
        var id = await NeuerTermin(status);

        await service.Loesche(id, null);

        Assert.That(await db.Termine.AnyAsync(t => t.Id == id), Is.False);
    }

    /// <summary>Ein Spielauftrag geht samt seiner Datei mit.</summary>
    [Test]
    public async Task Ein_Spielauftrag_geht_samt_Datei_mit()
    {
        var id = await NeuerTermin();
        var dateiId = await NeueDatei("spielauftrag-1");
        var auftrag = new Spielauftrag { TerminId = id, DateianhangId = dateiId };
        db.Spielauftraege.Add(auftrag);
        await db.SaveChangesAsync();
        db.DateianhangVerknuepfungen.Add(new DateianhangVerknuepfung { DateianhangId = dateiId, EntityType = "Spielauftrag", EntityId = auftrag.Id });
        await db.SaveChangesAsync();

        await service.Loesche(id, null);

        Assert.Multiple(async () =>
        {
            Assert.That(await db.Spielauftraege.AnyAsync(), Is.False);
            Assert.That(await db.Dateianhaenge.AnyAsync(d => d.Id == dateiId), Is.False);
            Assert.That(await db.DateianhangVerknuepfungen.AnyAsync(), Is.False);
            Assert.That(speicher.Objekte.ContainsKey("spielauftrag-1"), Is.False);
        });
    }

    /// <summary>Eine Datei nur an diesem Termin wird gelöscht, eine geteilte bleibt, nur die Verknüpfung entfällt.</summary>
    [Test]
    public async Task Nur_am_Termin_haengende_Dateien_gehen_geteilte_bleiben()
    {
        var id = await NeuerTermin();
        var nurHier = await NeueDatei("nur-hier", ("Termin", id));
        var geteilt = await NeueDatei("geteilt", ("Termin", id), ("Mitglied", mitgliedId));

        await service.Loesche(id, null);

        Assert.Multiple(async () =>
        {
            Assert.That(await db.Dateianhaenge.AnyAsync(d => d.Id == nurHier), Is.False);
            Assert.That(speicher.Objekte.ContainsKey("nur-hier"), Is.False);
            Assert.That(await db.Dateianhaenge.AnyAsync(d => d.Id == geteilt), Is.True);
            Assert.That(speicher.Objekte.ContainsKey("geteilt"), Is.True);
            Assert.That(await db.DateianhangVerknuepfungen.Where(v => v.DateianhangId == geteilt).Select(v => v.EntityType).ToListAsync(),
                Is.EqualTo(new[] { "Mitglied" }));
        });
    }

    /// <summary>Dateien anderer Termine bleiben unberührt.</summary>
    [Test]
    public async Task Dateien_anderer_Termine_bleiben()
    {
        var weg = await NeuerTermin();
        var bleibt = await NeuerTermin();
        var fremd = await NeueDatei("fremd", ("Termin", bleibt));

        await service.Loesche(weg, null);

        Assert.That(await db.Dateianhaenge.AnyAsync(d => d.Id == fremd), Is.True);
        Assert.That(speicher.Objekte.ContainsKey("fremd"), Is.True);
    }

    /// <summary>Die Vorschau zählt, was mitgelöscht würde, und meldet den Sperrgrund.</summary>
    [Test]
    public async Task Die_Vorschau_zaehlt_den_Umfang()
    {
        var id = await NeuerTermin();
        db.TerminZusagen.Add(new TerminZusage { TerminId = id, MitgliedId = mitgliedId, Uuid = Guid.NewGuid().ToString() });
        db.TerminAnwesenheiten.Add(new TerminAnwesenheit { TerminId = id, MitgliedId = mitgliedId });
        await db.SaveChangesAsync();
        await NeueDatei("eine", ("Termin", id));

        var vorschau = await service.Vorschau(id);

        Assert.Multiple(() =>
        {
            Assert.That(vorschau.Loeschbar, Is.True);
            Assert.That(vorschau.Sperrgrund, Is.Null);
            Assert.That(vorschau.Zusagen, Is.EqualTo(1));
            Assert.That(vorschau.Anwesenheiten, Is.EqualTo(1));
            Assert.That(vorschau.Dateien, Is.EqualTo(1));
            Assert.That(vorschau.HatSpielauftrag, Is.False);
        });
    }

    /// <summary>Die Vorschau eines gesperrten Termins sagt, warum.</summary>
    [Test]
    public async Task Die_Vorschau_nennt_den_Sperrgrund()
    {
        var id = await NeuerTermin(TerminStatus.ABGESCHLOSSEN);

        var vorschau = await service.Vorschau(id);

        Assert.That(vorschau.Loeschbar, Is.False);
        Assert.That(vorschau.Sperrgrund, Does.Contain("abgeschlossen"));
    }

    /// <summary>Ein unbekannter Termin ergibt 404, in Vorschau wie beim Löschen.</summary>
    [Test]
    public void Ein_unbekannter_Termin_ergibt_404()
    {
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Vorschau(999999))!.StatusCode, Is.EqualTo(404));
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Loesche(999999, null))!.StatusCode, Is.EqualTo(404));
    }

    /// <summary>Das Löschen steht im Ereignisprotokoll, mit Termin, Person und Umfang.</summary>
    [Test]
    public async Task Das_Loeschen_wird_protokolliert()
    {
        var id = await NeuerTermin(bezeichnung: "Doppelt");

        await service.Loesche(id, "admin@test.local");

        var eintrag = protokoll.Infos.Single();
        Assert.Multiple(() =>
        {
            Assert.That(eintrag.Bereich, Is.EqualTo(ProtokollBereich.SYSTEM));
            Assert.That(eintrag.Text, Does.Contain("Doppelt").And.Contain("01.05.2026"));
            Assert.That(eintrag.Benutzer, Is.EqualTo("admin@test.local"));
        });
    }

    /// <summary>Ein gesperrtes Löschen schreibt nichts ins Protokoll.</summary>
    [Test]
    public async Task Ein_gesperrtes_Loeschen_wird_nicht_protokolliert()
    {
        var id = await NeuerTermin(TerminStatus.ABGESCHLOSSEN);

        Assert.ThrowsAsync<HttpFehler>(() => service.Loesche(id, null));

        Assert.That(protokoll.Infos, Is.Empty);
    }
}
