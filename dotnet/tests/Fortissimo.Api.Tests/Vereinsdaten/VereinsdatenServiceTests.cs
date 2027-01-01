using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Api.Vereinsdaten;
using Fortissimo.Data;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Vereinsdaten;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fortissimo.Api.Tests.Vereinsdaten;

// Kein *.spec.ts fuer dieses Modul (vereinsdaten hat keine eigene TS-Testdatei) - die
// Faelle hier folgen direkt aus vereinsdaten.controller.ts/vereinsdaten.service.ts und
// docs/konzept/18-api-referenz.md.
public class VereinsdatenServiceTests
{
    private FortissimoDbContext db = null!;
    private VereinsdatenService service = null!;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("vereinsdaten", mitSeed: false);

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        var konfig = TestKonfiguration.Mit(("VEREINSNAME", "Test-Spielmannszug"));
        var dateianhaenge = new DateianhaengeService(new DateianhaengeRepository(db), new SpeicherFake(), konfig, db);
        service = new VereinsdatenService(new VereinsdatenRepository(db), konfig, dateianhaenge, NullLogger<VereinsdatenService>.Instance);
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    [Test]
    public async Task Lade_erzeugt_den_Datensatz_beim_ersten_Zugriff_mit_dem_konfigurierten_Namen()
    {
        var v = await service.Lade();
        Assert.That(v.Id, Is.EqualTo(1));
        Assert.That(v.Name, Is.EqualTo("Test-Spielmannszug"));
        Assert.That(v.UmsatzsteuerProzent, Is.EqualTo(7));
        Assert.That(v.Kleinunternehmer, Is.False);
    }

    [Test]
    public async Task Lade_liefert_beim_zweiten_Aufruf_denselben_Datensatz()
    {
        var erster = await service.Lade();
        var zweiter = await service.Lade();
        Assert.That(zweiter.AktualisiertAm, Is.EqualTo(erster.AktualisiertAm));
    }

    [Test]
    public async Task Speichere_aendert_nur_die_gesetzten_Felder()
    {
        await service.Lade();
        var geaendert = await service.Speichere(new UpdateVereinsdatenDto { Strasse = Feld<string>.Mit("Hauptstraße 1"), Ort = Feld<string>.Mit("Bremen") });

        Assert.That(geaendert.Strasse, Is.EqualTo("Hauptstraße 1"));
        Assert.That(geaendert.Ort, Is.EqualTo("Bremen"));
        Assert.That(geaendert.Name, Is.EqualTo("Test-Spielmannszug"), "unangetastete Felder bleiben unveraendert");
    }

    [Test]
    public async Task Speichere_erzeugt_den_Datensatz_falls_er_noch_nicht_existiert()
    {
        var geaendert = await service.Speichere(new UpdateVereinsdatenDto { Iban = Feld<string>.Mit("DE00 0000 0000 0000 0000 00") });
        Assert.That(geaendert.Iban, Is.EqualTo("DE00 0000 0000 0000 0000 00"));
    }

    // Nullbare Spalten lassen sich ueber ein ausdrueckliches null wieder loeschen (siehe
    // UpdateVereinsdatenDto).
    [Test]
    public async Task Nullbare_Felder_lassen_sich_wieder_loeschen()
    {
        await service.Speichere(new UpdateVereinsdatenDto { Strasse = Feld<string>.Mit("Hauptstraße 1") });
        var geaendert = await service.Speichere(new UpdateVereinsdatenDto { Strasse = Feld<string>.Mit(null) });
        Assert.That(geaendert.Strasse, Is.Null);
    }

    // Name ist Pflichttext (NOT NULL) - dass ein explizites null dafuer 400 statt eines
    // DB-Fehlers liefert (FeldPflicht<string>, Abweichung von update-vereinsdaten.dto.ts,
    // siehe Bericht), prueft VereinsdatenControllerTests auf HTTP-Ebene, wo die
    // DataAnnotations-Validierung tatsaechlich laeuft.

    // Kleinunternehmer (Bool-Flag, NOT NULL): ein explizites null wird wie bei
    // Musikstuecke.Repertoire stillschweigend ignoriert statt die Spalte zu beschaedigen.
    [Test]
    public async Task Kleinunternehmer_explizites_null_wird_ignoriert()
    {
        await service.Speichere(new UpdateVereinsdatenDto { Kleinunternehmer = Feld<bool?>.Mit(true) });
        var geaendert = await service.Speichere(new UpdateVereinsdatenDto { Kleinunternehmer = Feld<bool?>.Mit(null) });
        Assert.That(geaendert.Kleinunternehmer, Is.True);
    }

    [Test]
    public async Task Pflichtangaben_meldet_alle_drei_Luecken_wenn_nichts_gepflegt_ist()
    {
        var antwort = await service.PflichtangabenPruefen();
        Assert.That(antwort.Fehlend, Is.EquivalentTo(new[]
        {
            "Anschrift des Vereins", "Steuernummer oder Umsatzsteuer-Identifikationsnummer", "Bankverbindung",
        }));
    }

    [Test]
    public async Task Pflichtangaben_ist_leer_wenn_alles_gepflegt_ist()
    {
        await service.Speichere(new UpdateVereinsdatenDto
        {
            Strasse = Feld<string>.Mit("Hauptstraße 1"), Ort = Feld<string>.Mit("Bremen"),
            UstIdNr = Feld<string>.Mit("DE123456789"), Iban = Feld<string>.Mit("DE00 0000 0000 0000 0000 00"),
        });
        var antwort = await service.PflichtangabenPruefen();
        Assert.That(antwort.Fehlend, Is.Empty);
    }

    [Test]
    public async Task LadeVorlagen_synthetisiert_beide_Dokumentarten_wenn_noch_keine_gespeichert_ist()
    {
        var vorlagen = await service.LadeVorlagen();
        Assert.That(vorlagen.Select(v => v.Dokumentart), Is.EquivalentTo(new[] { Dokumentart.SPIELAUFTRAG, Dokumentart.RECHNUNG }));
        Assert.That(vorlagen, Has.All.Matches<DruckvorlageDto>(v => v.Id == 0 && v.Einleitung == null && v.Schluss == null));
    }

    [Test]
    public async Task SpeichereVorlage_legt_sie_beim_ersten_Mal_an_und_aendert_sie_danach()
    {
        var angelegt = await service.SpeichereVorlage(Dokumentart.SPIELAUFTRAG, new UpdateDruckvorlageDto { Einleitung = Feld<string>.Mit("Sehr geehrte Damen und Herren,") });
        Assert.That(angelegt.Id, Is.Not.EqualTo(0));
        Assert.That(angelegt.Einleitung, Is.EqualTo("Sehr geehrte Damen und Herren,"));
        Assert.That(angelegt.Schluss, Is.Null);

        var geaendert = await service.SpeichereVorlage(Dokumentart.SPIELAUFTRAG, new UpdateDruckvorlageDto { Schluss = Feld<string>.Mit("Mit freundlichen Grüßen") });
        Assert.That(geaendert.Id, Is.EqualTo(angelegt.Id));
        Assert.That(geaendert.Einleitung, Is.EqualTo("Sehr geehrte Damen und Herren,"), "ein weggelassenes Feld bleibt unangetastet");
        Assert.That(geaendert.Schluss, Is.EqualTo("Mit freundlichen Grüßen"));
    }

    [Test]
    public async Task SpeichereVorlage_loescht_ein_Feld_ueber_explizites_null()
    {
        await service.SpeichereVorlage(Dokumentart.RECHNUNG, new UpdateDruckvorlageDto { Einleitung = Feld<string>.Mit("Text") });
        var geaendert = await service.SpeichereVorlage(Dokumentart.RECHNUNG, new UpdateDruckvorlageDto { Einleitung = Feld<string>.Mit(null) });
        Assert.That(geaendert.Einleitung, Is.Null);
    }
}
