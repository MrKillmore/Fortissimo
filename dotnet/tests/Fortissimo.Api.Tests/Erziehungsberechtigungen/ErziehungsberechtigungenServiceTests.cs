using Fortissimo.Api.Common;
using Fortissimo.Api.Erziehungsberechtigungen;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Erziehungsberechtigungen;

public class ErziehungsberechtigungenServiceTests
{
    private FortissimoDbContext db = null!;
    private ErziehungsberechtigungenService service = null!;
    private int kindId, elternId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("erziehungsberechtigungen");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        var aktivId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "mitgliedsstatus" && w.Wert == "aktiv")).Id;
        var kind = new Mitglied { Vorname = "Kind", Nachname = "Muster", MitgliedsstatusId = aktivId };
        var eltern = new Mitglied { Vorname = "Eltern", Nachname = "Muster", MitgliedsstatusId = aktivId };
        db.Mitglieder.AddRange(kind, eltern);
        await db.SaveChangesAsync();
        kindId = kind.Id;
        elternId = eltern.Id;
        service = new ErziehungsberechtigungenService(new ErziehungsberechtigungenRepository(db));
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    // erziehungsberechtigungen.service.spec.ts: "lists all Erziehungsberechtigte eines Kindes"
    [Test]
    public async Task Listet_alle_Erziehungsberechtigten_eines_Kindes()
    {
        await service.Create(kindId, elternId);
        var alle = await service.FindAllForKind(kindId);
        Assert.That(alle, Has.Count.EqualTo(1));
        Assert.That(alle[0].Erziehungsberechtigter.Id, Is.EqualTo(elternId));
        Assert.That(alle[0].Erziehungsberechtigter.Vorname, Is.EqualTo("Eltern"));
    }

    // erziehungsberechtigungen.service.spec.ts: "lehnt eine Verknüpfung mit sich selbst ab"
    [Test]
    public void Verknuepfung_mit_sich_selbst_ist_400() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Create(kindId, kindId))!.StatusCode, Is.EqualTo(400));

    // erziehungsberechtigungen.service.spec.ts: "wirft NotFoundException, wenn das Kind nicht existiert"
    [Test]
    public void Unbekanntes_Kind_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Create(9999, elternId))!.StatusCode, Is.EqualTo(404));

    // erziehungsberechtigungen.service.spec.ts: "wirft NotFoundException, wenn der Erziehungsberechtigte nicht existiert"
    [Test]
    public void Unbekannter_Erziehungsberechtigter_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Create(kindId, 9999))!.StatusCode, Is.EqualTo(404));

    // erziehungsberechtigungen.service.spec.ts: "lehnt eine bereits bestehende Verknüpfung ab"
    [Test]
    public async Task Bestehende_Verknuepfung_ist_400()
    {
        await service.Create(kindId, elternId);
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Create(kindId, elternId))!.StatusCode, Is.EqualTo(400));
    }

    // erziehungsberechtigungen.service.spec.ts: "wirft NotFoundException beim Löschen einer nicht existierenden Verknüpfung"
    [Test]
    public void Loeschen_einer_unbekannten_Verknuepfung_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Delete(9999))!.StatusCode, Is.EqualTo(404));

    // erziehungsberechtigungen.service.spec.ts: "löscht eine bestehende Verknüpfung"
    [Test]
    public async Task Loescht_eine_bestehende_Verknuepfung()
    {
        var angelegt = await service.Create(kindId, elternId);
        await service.Delete(angelegt.Id);
        Assert.That(await service.FindAllForKind(kindId), Is.Empty);
    }
}
