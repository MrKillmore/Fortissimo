using Fortissimo.Api.Termine;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Termine;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Termine;

/// <summary>
/// Prüft, wann ein Termin sich selbst auf „abgeschlossen“ setzt: durchgeführt, Anwesenheit gepflegt, Rechnung (bei Preis) bezahlt oder storniert.
/// </summary>
public class TerminAbschlussServiceTests
{
    private Testdatenbank datenbank = null!;
    private FortissimoDbContext db = null!;
    private TerminAbschlussService service = null!;
    private int terminartId;
    private int mitgliedId;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("terminabschluss");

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
        service = new TerminAbschlussService(db);
    }

    private async Task<int> Termin(TerminStatus status, int? preisCent = null, bool anwesenheit = true, RechnungStatus? rechnung = null)
    {
        var t = new Termin { Bezeichnung = "T", Datum = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc), TerminartId = terminartId, Status = status, PreisCent = preisCent };
        db.Termine.Add(t);
        await db.SaveChangesAsync();
        if (anwesenheit) db.TerminAnwesenheiten.Add(new TerminAnwesenheit { TerminId = t.Id, MitgliedId = mitgliedId });
        if (rechnung is { } r)
            db.Rechnungen.Add(new Rechnung { TerminId = t.Id, BruttoCent = 100, SteuersatzProzent = 7, SteuerbetragCent = 7, Status = r });
        await db.SaveChangesAsync();
        return t.Id;
    }

    private async Task<TerminStatus> Status(int id) => await db.Termine.AsNoTracking().Where(t => t.Id == id).Select(t => t.Status).SingleAsync();

    /// <summary>Durchgeführt, bezahlt und mit Anwesenheit: Der Termin schließt sich ab.</summary>
    [Test]
    public async Task Durchgefuehrt_bezahlt_mit_Anwesenheit_schliesst_ab()
    {
        var id = await Termin(TerminStatus.DURCHGEFUEHRT, 10000, rechnung: RechnungStatus.BEZAHLT);

        Assert.That(await service.PruefeUndSchliesse(id), Is.True);
        Assert.That(await Status(id), Is.EqualTo(TerminStatus.ABGESCHLOSSEN));
    }

    /// <summary>Eine stornierte Rechnung genügt ebenso wie eine bezahlte.</summary>
    [Test]
    public async Task Eine_stornierte_Rechnung_genuegt()
    {
        var id = await Termin(TerminStatus.DURCHGEFUEHRT, 10000, rechnung: RechnungStatus.STORNIERT);

        Assert.That(await service.PruefeUndSchliesse(id), Is.True);
    }

    /// <summary>Ohne Preis braucht ein durchgeführter Termin mit Anwesenheit keine Rechnung.</summary>
    [Test]
    public async Task Ohne_Preis_genuegt_die_Anwesenheit()
    {
        var id = await Termin(TerminStatus.DURCHGEFUEHRT);

        Assert.That(await service.PruefeUndSchliesse(id), Is.True);
    }

    /// <summary>Die Vorauszahlung: Bezahlt vor dem Auftritt schließt nichts ab – erst der Status „durchgeführt“ tut es.</summary>
    [Test]
    public async Task Vorauszahlung_schliesst_erst_beim_Durchfuehren_ab()
    {
        var id = await Termin(TerminStatus.BESTAETIGT, 10000, anwesenheit: false, rechnung: RechnungStatus.BEZAHLT);
        Assert.That(await service.PruefeUndSchliesse(id), Is.False);

        await db.Termine.Where(t => t.Id == id).ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TerminStatus.DURCHGEFUEHRT));
        db.TerminAnwesenheiten.Add(new TerminAnwesenheit { TerminId = id, MitgliedId = mitgliedId });
        await db.SaveChangesAsync();

        Assert.That(await service.PruefeUndSchliesse(id), Is.True);
        Assert.That(await Status(id), Is.EqualTo(TerminStatus.ABGESCHLOSSEN));
    }

    /// <summary>Fehlt etwas, bleibt der Termin durchgeführt.</summary>
    [Test]
    public async Task Ohne_Anwesenheit_ohne_Rechnung_oder_mit_offener_Rechnung_bleibt_er_offen()
    {
        var ohneAnwesenheit = await Termin(TerminStatus.DURCHGEFUEHRT, anwesenheit: false);
        var ohneRechnung = await Termin(TerminStatus.DURCHGEFUEHRT, 10000);
        var offen = await Termin(TerminStatus.DURCHGEFUEHRT, 10000, rechnung: RechnungStatus.OFFEN);

        Assert.Multiple(async () =>
        {
            Assert.That(await service.PruefeUndSchliesse(ohneAnwesenheit), Is.False);
            Assert.That(await service.PruefeUndSchliesse(ohneRechnung), Is.False);
            Assert.That(await service.PruefeUndSchliesse(offen), Is.False);
        });
    }

    /// <summary>Ein Termin, der nicht „durchgeführt“ ist, wird nie automatisch abgeschlossen.</summary>
    [TestCase(TerminStatus.ANGEFRAGT)]
    [TestCase(TerminStatus.BESTAETIGT)]
    [TestCase(TerminStatus.STORNIERT)]
    public async Task Andere_Status_werden_nicht_abgeschlossen(TerminStatus status)
    {
        var id = await Termin(status, 10000, rechnung: RechnungStatus.BEZAHLT);

        Assert.That(await service.PruefeUndSchliesse(id), Is.False);
        Assert.That(await Status(id), Is.EqualTo(status));
    }

    /// <summary>Einmal abgeschlossen, bleibt der Termin es auch, wenn die Rechnung später wieder offen wird.</summary>
    [Test]
    public async Task Keine_automatische_Rueckstellung()
    {
        var id = await Termin(TerminStatus.DURCHGEFUEHRT, 10000, rechnung: RechnungStatus.BEZAHLT);
        await service.PruefeUndSchliesse(id);
        await db.Rechnungen.Where(r => r.TerminId == id).ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, RechnungStatus.OFFEN));

        Assert.That(await service.PruefeUndSchliesse(id), Is.False);
        Assert.That(await Status(id), Is.EqualTo(TerminStatus.ABGESCHLOSSEN));
    }

    /// <summary>Der Sammelabschluss schließt die genannten Termine ab und lässt stornierte unberührt.</summary>
    [Test]
    public async Task Der_Sammelabschluss_laesst_stornierte_Termine_in_Ruhe()
    {
        var alt = await Termin(TerminStatus.BESTAETIGT, anwesenheit: false);
        var storniert = await Termin(TerminStatus.STORNIERT, anwesenheit: false);

        var anzahl = await service.SchliesseAb([alt, storniert]);

        Assert.Multiple(async () =>
        {
            Assert.That(anzahl, Is.EqualTo(1));
            Assert.That(await Status(alt), Is.EqualTo(TerminStatus.ABGESCHLOSSEN));
            Assert.That(await Status(storniert), Is.EqualTo(TerminStatus.STORNIERT));
        });
    }

    /// <summary>Wer einen vollständig bezahlten Termin im Formular auf „durchgeführt“ setzt, bekommt ihn sofort als „abgeschlossen“ zurück.</summary>
    [Test]
    public async Task Das_Setzen_auf_durchgefuehrt_im_Service_liefert_gleich_abgeschlossen()
    {
        var id = await Termin(TerminStatus.BESTAETIGT, 10000, rechnung: RechnungStatus.BEZAHLT);
        var termine = new TermineService(new TermineRepository(db), service);

        var dto = await termine.Update(id, new UpdateTerminDto { Status = Feld<TerminStatus?>.Mit(TerminStatus.DURCHGEFUEHRT) });

        Assert.That(dto.Status, Is.EqualTo(TerminStatus.ABGESCHLOSSEN));
        Assert.That(await Status(id), Is.EqualTo(TerminStatus.ABGESCHLOSSEN));
    }
}
