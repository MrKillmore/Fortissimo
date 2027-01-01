using Fortissimo.Api.Common;
using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Dateianhaenge;

public class DateianhaengeServiceTests
{
    private FortissimoDbContext db = null!;
    private DateianhaengeService service = null!;
    private SpeicherFake speicher = null!;
    private int kategorieId;
    private int adminUserId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("dateianhaenge");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        kategorieId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "dateikategorien" && w.Wert == "Dokument")).Id;
        adminUserId = (await db.Users.SingleAsync(u => u.Email == "admin@test.local")).Id;
        speicher = new SpeicherFake();
        service = new DateianhaengeService(new DateianhaengeRepository(db), speicher, TestKonfiguration.Mit(("MAX_UPLOAD_MB", "1")), db);
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    private static IFormFile Datei(string inhalt, string dateiname = "satzung.pdf", string mimeType = "application/pdf")
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(inhalt);
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "datei", dateiname) { Headers = new HeaderDictionary(), ContentType = mimeType };
    }

    // dateianhaenge.service.spec.ts: "uploads to storage and creates the DB row for the freien Ablagebereich"
    [Test]
    public async Task Legt_einen_freien_Dateianhang_an()
    {
        var angelegt = await service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);

        Assert.That(angelegt.Dateiname, Is.EqualTo("satzung.pdf"));
        Assert.That(angelegt.MimeType, Is.EqualTo("application/pdf"));
        // Keine Verknuepfung heisst "freier Ablagebereich" - seit v3.1.0 der Satz, der
        // frueher "entityType und entityId sind beide null" hiess.
        Assert.That(angelegt.Verknuepfungen, Is.Empty);
        Assert.That(angelegt.StorageKey, Does.EndWith("-satzung.pdf"));
        Assert.That(speicher.Objekte.ContainsKey(angelegt.StorageKey), Is.True);
    }

    // Ersetzt "stellt Umlaute im Dateinamen wieder her, die multer als latin1 liefert" aus
    // dateianhaenge.service.spec.ts: die Reparatur ist bewusst NICHT portiert (siehe
    // DateianhaengeService.Upload) - ASP.NET liefert IFormFile.FileName bereits korrekt als
    // UTF-8, dieser Test belegt, dass der Name unveraendert durchgereicht wird.
    [Test]
    public async Task Umlaute_im_Dateinamen_bleiben_unveraendert_ohne_Reparatur()
    {
        var angelegt = await service.Upload(Datei("x", "Tenorflöte.pdf"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);

        Assert.That(angelegt.Dateiname, Is.EqualTo("Tenorflöte.pdf"));
        Assert.That(angelegt.StorageKey, Does.EndWith("-Tenorflöte.pdf"));
    }

    // dateianhaenge.service.spec.ts: "uploads with an entity reference when both entityType
    // and entityId are given" + die vier weiteren erlaubten Typen (Musikstueck,
    // Ausruestungsgegenstand, Kunde, Instrumententyp) - als ein parametrisierter Test statt
    // fuenf fast identischer Methoden.
    [TestCase("Mitglied")]
    [TestCase("Musikstueck")]
    [TestCase("Ausruestungsgegenstand")]
    [TestCase("Termin")]
    [TestCase("Kunde")]
    [TestCase("Instrumententyp")]
    // Seit v3.1.0 dazu - Spielauftrag und Rechnung kehren zurueck, weil eine Datei jetzt an
    // mehreren Datensaetzen haengen kann und ihr PDF nicht mehr zwischen Kundenakte und
    // Vorgang zu waehlen zwingt.
    [TestCase("Probenreihe")]
    [TestCase("Einzelprobe")]
    [TestCase("Terminart")]
    [TestCase("Vereinsdaten")]
    [TestCase("Spielauftrag")]
    [TestCase("Rechnung")]
    public async Task Erlaubte_entityTypes_werden_uebernommen(string entityType)
    {
        var angelegt = await service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId, EntityType = entityType, EntityId = 5 }, adminUserId);
        // Der Bezug aus dem Upload wird die erste Verknuepfung.
        Assert.That(angelegt.Verknuepfungen, Has.Count.EqualTo(1));
        Assert.That(angelegt.Verknuepfungen[0].EntityType, Is.EqualTo(entityType));
        Assert.That(angelegt.Verknuepfungen[0].EntityId, Is.EqualTo(5));
    }

    // dateianhaenge.service.spec.ts: "rejects an entityId without an entityType"
    [Test]
    public void EntityId_ohne_entityType_ist_400()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() =>
            service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId, EntityId = 5 }, adminUserId));
        Assert.That(fehler!.StatusCode, Is.EqualTo(400));
    }

    // dateianhaenge.service.spec.ts: "rejects an entityType without an entityId"
    [Test]
    public void EntityType_ohne_entityId_ist_400()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() =>
            service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId, EntityType = "Mitglied" }, adminUserId));
        Assert.That(fehler!.StatusCode, Is.EqualTo(400));
    }

    // dateianhaenge.service.spec.ts: "rejects an unknown entityType"
    [Test]
    public void Unbekannter_entityType_ist_400()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() =>
            service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId, EntityType = "Instrument", EntityId = 1 }, adminUserId));
        Assert.That(fehler!.StatusCode, Is.EqualTo(400));
    }

    // Folgearbeiten aus Plan 1: MaxUploadMb wird jetzt tatsaechlich ausgewertet (hier ueber
    // Konfiguration statt Kestrel/FormOptions gepruefte, exakte Geschaeftsregel).
    [Test]
    public void Datei_ueber_MaxUploadMb_ist_413()
    {
        var zweiMb = new string('a', 2 * 1024 * 1024);
        var fehler = Assert.ThrowsAsync<HttpFehler>(() =>
            service.Upload(Datei(zweiMb), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId));
        Assert.That(fehler!.StatusCode, Is.EqualTo(413));
    }

    // dateianhaenge.service.spec.ts (getForDownload): "throws NotFoundException when the
    // attachment does not exist"
    [Test]
    public void FindById_unbekannt_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.FindById(9999))!.StatusCode, Is.EqualTo(404));

    // dateianhaenge.service.spec.ts (delete): "throws NotFoundException when the attachment
    // does not exist"
    [Test]
    public void Delete_unbekannt_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Delete(9999))!.StatusCode, Is.EqualTo(404));

    // dateianhaenge.service.spec.ts (delete): "removes the object from storage and the DB
    // row when it exists"
    [Test]
    public async Task Delete_entfernt_Speicherobjekt_und_Datenbankzeile()
    {
        var angelegt = await service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);
        await service.Delete(angelegt.Id);

        Assert.That(speicher.Objekte.ContainsKey(angelegt.StorageKey), Is.False);
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.FindById(angelegt.Id))!.StatusCode, Is.EqualTo(404));
    }

    // Repository: nurFreie ueberwiegt einen zugleich angegebenen entityType/entityId-Filter
    // (siehe DateianhaengeRepository.FindMany, Nachbildung des Objektliteral-Verhaltens aus
    // dateianhaenge.repository.ts).
    [Test]
    public async Task NurFreie_ueberwiegt_gleichzeitig_angegebenen_entityType()
    {
        var frei = await service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);
        await service.Upload(Datei("y"), new CreateDateianhangDto { KategorieId = kategorieId, EntityType = "Kunde", EntityId = 1 }, adminUserId);

        var liste = await service.List(new ListDateianhaengeQueryDto { EntityType = "Kunde", EntityId = 1, NurFreie = true });

        Assert.That(liste.Select(d => d.Id), Is.EqualTo(new[] { frei.Id }));
    }

    // -- Metadaten pflegen (Befund B-02) --------------------------------------------
    //
    // Weder die TypeScript-Fassung noch die Portierung konnten das: Der alte Controller
    // hatte Get, Post, Get(:id), Get(:id/download) und Delete(:id), kein PATCH, und im
    // dto-Ordner lag kein Update-DTO. Die Luecke bestand also von Anfang an.

    [Test]
    public async Task Benennt_einen_Anhang_um_ohne_die_Datei_anzufassen()
    {
        var angelegt = await service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);

        var geaendert = await service.Update(angelegt.Id, new UpdateDateianhangDto
        {
            Dateiname = Feld<string>.Mit("Vereinssatzung 2026.pdf"),
        });

        Assert.Multiple(() =>
        {
            Assert.That(geaendert.Dateiname, Is.EqualTo("Vereinssatzung 2026.pdf"));
            // Der Ablageschluessel ist eine interne Adresse und bleibt, wo er ist - sonst
            // muesste die Datei in der Ablage mitwandern.
            Assert.That(geaendert.StorageKey, Is.EqualTo(angelegt.StorageKey));
            Assert.That(geaendert.GroesseBytes, Is.EqualTo(angelegt.GroesseBytes));
            Assert.That(geaendert.MimeType, Is.EqualTo(angelegt.MimeType));
        });
    }

    [Test]
    public async Task Ein_nicht_gesetztes_Feld_bleibt_unangetastet()
    {
        var angelegt = await service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);

        var geaendert = await service.Update(angelegt.Id, new UpdateDateianhangDto());

        Assert.Multiple(() =>
        {
            Assert.That(geaendert.Dateiname, Is.EqualTo(angelegt.Dateiname));
            Assert.That(geaendert.KategorieId, Is.EqualTo(angelegt.KategorieId));
        });
    }

    [Test]
    public async Task Verschiebt_einen_Anhang_in_eine_andere_Kategorie()
    {
        // Der Seed legt mehrere Dateikategorien an - hier genuegt irgendeine andere.
        var andere = (await db.StammdatenWerte
            .FirstAsync(w => w.Kategorie.Key == "dateikategorien" && w.Wert != "Dokument")).Id;
        var angelegt = await service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);

        var geaendert = await service.Update(angelegt.Id, new UpdateDateianhangDto { KategorieId = Feld<int?>.Mit(andere) });

        Assert.That(geaendert.KategorieId, Is.EqualTo(andere));
    }

    /// Eine erfundene Kategorie ergibt 400 und nicht eine Fremdschluessel-Verletzung als
    /// 500 - dieselbe Vorsorge wie in TerminartenService und InstrumententypenService.
    [Test]
    public async Task Eine_unbekannte_Kategorie_wird_abgewiesen()
    {
        var angelegt = await service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() =>
            service.Update(angelegt.Id, new UpdateDateianhangDto { KategorieId = Feld<int?>.Mit(999999) }));

        Assert.That(fehler!.StatusCode, Is.EqualTo(400));
    }

    [Test]
    public void Ein_unbekannter_Anhang_ergibt_404()
    {
        var fehler = Assert.ThrowsAsync<HttpFehler>(() =>
            service.Update(999999, new UpdateDateianhangDto { Dateiname = Feld<string>.Mit("egal.pdf") }));

        Assert.That(fehler!.StatusCode, Is.EqualTo(404));
    }

    // -- Mehrfachverknuepfung (seit v3.1.0) ------------------------------------------------

    /// Der eigentliche Zweck des Umbaus: dieselbe Datei an mehreren Datensaetzen.
    [Test]
    public async Task Eine_Datei_haengt_an_mehreren_Datensaetzen()
    {
        var angelegt = await service.Upload(Datei("x"),
            new CreateDateianhangDto { KategorieId = kategorieId, EntityType = "Kunde", EntityId = 3 }, adminUserId);

        var erweitert = await service.Verknuepfe(angelegt.Id,
            new CreateVerknuepfungDto { EntityType = "Termin", EntityId = 7 });

        Assert.That(erweitert.Verknuepfungen.Select(v => (v.EntityType, v.EntityId)),
            Is.EquivalentTo(new[] { ("Kunde", 3), ("Termin", 7) }));
    }

    /// Wird der Datensatz geloescht, geht seine Verknuepfung mit - **die Datei bleibt**.
    ///
    /// `DateianhangVerknuepfung` ist polymorph: `EntityType` als Zeichenkette, `EntityId`
    /// als blanker `int` ohne Fremdschluessel. Die Datenbank kann diesen Bezug also nicht
    /// schuetzen, und bis v3.1.34 tat es auch niemand sonst: Wer eine Datei an einen Kunden
    /// gehaengt und den Kunden geloescht hatte, behielt eine Zeile, die auf nichts mehr
    /// zeigt (Befund D-3). Sichtbar war sie nirgends - im freien Ablagebereich nicht, weil
    /// `Verknuepfungen.Count == 0` nicht zutraf, und beim Kunden nicht, weil es ihn nicht
    /// mehr gab.
    ///
    /// Geprueft wird ueber `GenericRepository.Delete`, weil dort die zentrale Stelle ist:
    /// Sechs der zwoelf anhangfaehigen Entitaeten loeschen darueber.
    [Test]
    public async Task Mit_dem_Datensatz_geht_seine_Verknuepfung_und_die_Datei_bleibt()
    {
        var kunde = new Fortissimo.Data.Entitaeten.Kunde { Name = "Loeschkunde" };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();

        var angelegt = await service.Upload(Datei("x"),
            new CreateDateianhangDto { KategorieId = kategorieId, EntityType = "Kunde", EntityId = kunde.Id }, adminUserId);

        await new Fortissimo.Api.Kunden.KundenRepository(db).Delete(kunde.Id);

        Assert.Multiple(async () =>
        {
            Assert.That(await db.DateianhangVerknuepfungen.CountAsync(v => v.EntityType == "Kunde" && v.EntityId == kunde.Id),
                Is.EqualTo(0), "die Verknuepfung zeigt auf nichts mehr");
            Assert.That(await db.Dateianhaenge.AnyAsync(a => a.Id == angelegt.Id), Is.True,
                "die Datei selbst bleibt - sie liegt danach im freien Ablagebereich");
        });
    }

    /// Dieselbe Verknuepfung zweimal ist ein Bedienfehler - die Unique-Bedingung wuerde sie
    /// ohnehin ablehnen, nur als 500 statt mit einem Satz, der es erklaert.
    [Test]
    public async Task Dieselbe_Verknuepfung_zweimal_ist_409()
    {
        var angelegt = await service.Upload(Datei("x"),
            new CreateDateianhangDto { KategorieId = kategorieId, EntityType = "Kunde", EntityId = 3 }, adminUserId);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Verknuepfe(angelegt.Id,
            new CreateVerknuepfungDto { EntityType = "Kunde", EntityId = 3 }))!;
        Assert.That(fehler.StatusCode, Is.EqualTo(409));
    }

    /// **"ausser natuerlich mit sich selbst"** (Vorgabe des Nutzers): Eine Datei laesst sich
    /// nicht an eine Datei haengen - "Dateianhang" steht nicht in ErlaubteEntityTypes.
    [Test]
    public async Task Eine_Datei_laesst_sich_nicht_an_eine_Datei_haengen()
    {
        var eine = await service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);
        var andere = await service.Upload(Datei("y"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Verknuepfe(eine.Id,
            new CreateVerknuepfungDto { EntityType = "Dateianhang", EntityId = andere.Id }))!;
        Assert.That(fehler.StatusCode, Is.EqualTo(400));
    }

    /// Das Loesen nimmt die Verknuepfung weg, **nicht die Datei** - auch wenn es die letzte
    /// war. Sie liegt danach im freien Ablagebereich.
    [Test]
    public async Task Loesen_der_letzten_Verknuepfung_laesst_die_Datei_stehen()
    {
        var angelegt = await service.Upload(Datei("x"),
            new CreateDateianhangDto { KategorieId = kategorieId, EntityType = "Kunde", EntityId = 3 }, adminUserId);

        var gelöst = await service.Loese(angelegt.Id, angelegt.Verknuepfungen[0].Id);

        Assert.That(gelöst.Verknuepfungen, Is.Empty);
        Assert.That(await service.FindById(angelegt.Id), Is.Not.Null);
        Assert.That(speicher.Objekte.ContainsKey(angelegt.StorageKey), Is.True, "die Bytes bleiben liegen");
    }

    /// Eine fremde Verknuepfungs-Id ergibt 404 und nicht etwa ein stilles Nichts - sonst
    /// liesse sich ueber den Endpunkt die Verknuepfung einer ANDEREN Datei loesen.
    [Test]
    public async Task Eine_fremde_Verknuepfung_laesst_sich_nicht_loesen()
    {
        var eine = await service.Upload(Datei("x"),
            new CreateDateianhangDto { KategorieId = kategorieId, EntityType = "Kunde", EntityId = 3 }, adminUserId);
        var andere = await service.Upload(Datei("y"),
            new CreateDateianhangDto { KategorieId = kategorieId, EntityType = "Termin", EntityId = 4 }, adminUserId);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.Loese(eine.Id, andere.Verknuepfungen[0].Id))!;
        Assert.That(fehler.StatusCode, Is.EqualTo(404));
    }

    /// Der Filter muss beide Teile auf DIESELBE Verknuepfung anwenden: Eine Datei an
    /// "Termin 7" und "Kunde 3" darf unter "Kunde 7" nicht auftauchen.
    [Test]
    public async Task Der_Filter_verwechselt_Typ_und_Id_zweier_Verknuepfungen_nicht()
    {
        var angelegt = await service.Upload(Datei("x"),
            new CreateDateianhangDto { KategorieId = kategorieId, EntityType = "Termin", EntityId = 7 }, adminUserId);
        await service.Verknuepfe(angelegt.Id, new CreateVerknuepfungDto { EntityType = "Kunde", EntityId = 3 });

        var treffer = await service.List(new ListDateianhaengeQueryDto { EntityType = "Kunde", EntityId = 7 });

        Assert.That(treffer, Is.Empty);
    }
    // -- Sammelaktionen (Nutzer am 2026-09-20) ---------------------------------------
    //
    // Beide arbeiten nach **alles oder nichts**: Steht eine unbekannte Id in der Liste,
    // geschieht gar nichts. Das ist die vorhersagbarere Zusage - wer vierzig Dateien
    // markiert hat, kann einem Teilerfolg nicht ansehen, welche zwanzig er noch einmal
    // anfassen muss. Die drei Zusicherungen mit dem Nachsatz "und nichts ist passiert"
    // haengen genau daran; ohne sie bliebe ein halb ausgefuehrter Lauf unbemerkt.

    [Test]
    public async Task Sammelkategorie_setzt_die_Kategorie_der_angegebenen_Anhaenge()
    {
        var andere = (await db.StammdatenWerte
            .FirstAsync(w => w.Kategorie.Key == "dateikategorien" && w.Wert != "Dokument")).Id;
        var eins = await service.Upload(Datei("x", "eins.pdf"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);
        var zwei = await service.Upload(Datei("y", "zwei.pdf"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);
        // Der dritte steht NICHT in der Liste - ohne ihn bliebe gruen, was stumpf alle
        // Anhaenge umsortiert.
        var drei = await service.Upload(Datei("z", "drei.pdf"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);

        var ergebnis = await service.SetzeKategorie(new SammelKategorieDto
        {
            Ids = [eins.Id, zwei.Id],
            KategorieId = andere,
        });

        Assert.That(ergebnis.Anzahl, Is.EqualTo(2));
        Assert.Multiple(async () =>
        {
            Assert.That((await service.FindById(eins.Id)).KategorieId, Is.EqualTo(andere));
            Assert.That((await service.FindById(zwei.Id)).KategorieId, Is.EqualTo(andere));
            Assert.That((await service.FindById(drei.Id)).KategorieId, Is.EqualTo(kategorieId));
        });
    }

    [Test]
    public async Task Sammelkategorie_mit_unbekannter_Kategorie_ist_400_und_aendert_nichts()
    {
        var angelegt = await service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.SetzeKategorie(new SammelKategorieDto
        {
            Ids = [angelegt.Id],
            KategorieId = 999999,
        }));

        Assert.That(fehler!.StatusCode, Is.EqualTo(400));
        Assert.That((await service.FindById(angelegt.Id)).KategorieId, Is.EqualTo(kategorieId));
    }

    [Test]
    public async Task Sammelkategorie_mit_unbekannter_Datei_ist_404_und_aendert_nichts()
    {
        var andere = (await db.StammdatenWerte
            .FirstAsync(w => w.Kategorie.Key == "dateikategorien" && w.Wert != "Dokument")).Id;
        var angelegt = await service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() => service.SetzeKategorie(new SammelKategorieDto
        {
            Ids = [angelegt.Id, 999999],
            KategorieId = andere,
        }));

        Assert.That(fehler!.StatusCode, Is.EqualTo(404));
        // Der bekannte Anhang der Liste bleibt, wo er war - alles oder nichts.
        Assert.That((await service.FindById(angelegt.Id)).KategorieId, Is.EqualTo(kategorieId));
    }

    [Test]
    public async Task Sammelloeschen_entfernt_Zeilen_und_Speicherobjekte()
    {
        var eins = await service.Upload(Datei("x", "eins.pdf"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);
        var zwei = await service.Upload(Datei("y", "zwei.pdf"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);
        var drei = await service.Upload(Datei("z", "drei.pdf"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);

        var ergebnis = await service.LoescheMehrere(new SammelLoeschenDto { Ids = [eins.Id, zwei.Id] });

        Assert.That(ergebnis.Anzahl, Is.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(speicher.Objekte.ContainsKey(eins.StorageKey), Is.False);
            Assert.That(speicher.Objekte.ContainsKey(zwei.StorageKey), Is.False);
            // Der dritte ist unangetastet - Datenbankzeile UND Speicherobjekt.
            Assert.That(speicher.Objekte.ContainsKey(drei.StorageKey), Is.True);
            Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.FindById(eins.Id))!.StatusCode, Is.EqualTo(404));
            Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.FindById(zwei.Id))!.StatusCode, Is.EqualTo(404));
        });
        Assert.That((await service.FindById(drei.Id)).Dateiname, Is.EqualTo("drei.pdf"));
    }

    [Test]
    public async Task Sammelloeschen_mit_unbekannter_Datei_ist_404_und_loescht_nichts()
    {
        var angelegt = await service.Upload(Datei("x"), new CreateDateianhangDto { KategorieId = kategorieId }, adminUserId);

        var fehler = Assert.ThrowsAsync<HttpFehler>(() =>
            service.LoescheMehrere(new SammelLoeschenDto { Ids = [angelegt.Id, 999999] }));

        Assert.That(fehler!.StatusCode, Is.EqualTo(404));
        Assert.Multiple(async () =>
        {
            Assert.That(speicher.Objekte.ContainsKey(angelegt.StorageKey), Is.True);
            Assert.That((await service.FindById(angelegt.Id)).Dateiname, Is.EqualTo("satzung.pdf"));
        });
    }
}
