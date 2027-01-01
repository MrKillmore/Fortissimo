using Fortissimo.Api.Common;
using Fortissimo.Api.Instrumentenzuordnungen;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Instrumentenzuordnungen;
using Fortissimo.Shared.Json;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Instrumentenzuordnungen;

public class InstrumentenzuordnungenServiceTests
{
    private FortissimoDbContext db = null!;
    private InstrumentenzuordnungenService service = null!;
    private int mitgliedId, vortragsartId, instrumententypId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("instrumentenzuordnungen");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();

        var stati = await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").ToListAsync();
        vortragsartId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "vortragsarten" && w.Wert == "Marsch")).Id;
        var mitglied = new Mitglied { Vorname = "Anna", Nachname = "Muster", MitgliedsstatusId = stati.Single(w => w.Wert == "aktiv").Id };
        var instrumententyp = new Instrumententyp { Wert = "Piccolo" };
        db.Mitglieder.Add(mitglied);
        db.Instrumententypen.Add(instrumententyp);
        await db.SaveChangesAsync();
        mitgliedId = mitglied.Id;
        instrumententypId = instrumententyp.Id;

        service = new InstrumentenzuordnungenService(new InstrumentenzuordnungenRepository(db));
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    // instrumentenzuordnungen.service.spec.ts: "lists all Instrumentenzuordnungen of a Mitglied"
    [Test]
    public async Task Listet_alle_Instrumentenzuordnungen_eines_Mitglieds()
    {
        await service.Create(mitgliedId, new CreateInstrumentenzuordnungDto { VortragsartId = vortragsartId, InstrumententypId = instrumententypId, Stimme = 1 });
        var alle = await service.FindAllForMitglied(mitgliedId);
        Assert.That(alle, Has.Count.EqualTo(1));
        Assert.That(alle[0].MitgliedId, Is.EqualTo(mitgliedId));
    }

    // instrumentenzuordnungen.service.spec.ts: "creates an Instrumentenzuordnung for a Mitglied"
    [Test]
    public async Task Legt_eine_Instrumentenzuordnung_an()
    {
        var z = await service.Create(mitgliedId, new CreateInstrumentenzuordnungDto { VortragsartId = vortragsartId, InstrumententypId = instrumententypId, Stimme = 2 });
        Assert.That(z.MitgliedId, Is.EqualTo(mitgliedId));
        Assert.That(z.VortragsartId, Is.EqualTo(vortragsartId));
        Assert.That(z.InstrumententypId, Is.EqualTo(instrumententypId));
        Assert.That(z.Stimme, Is.EqualTo(2));
    }

    // instrumentenzuordnungen.service.spec.ts: "throws NotFoundException when updating a non-existent Instrumentenzuordnung"
    [Test]
    public void Aendern_einer_unbekannten_Zuordnung_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, new UpdateInstrumentenzuordnungDto()))!.StatusCode, Is.EqualTo(404));

    // instrumentenzuordnungen.service.spec.ts: "updates an existing Instrumentenzuordnung"
    [Test]
    public async Task Aendert_die_Stimme()
    {
        var angelegt = await service.Create(mitgliedId, new CreateInstrumentenzuordnungDto { VortragsartId = vortragsartId, InstrumententypId = instrumententypId, Stimme = 1 });
        var geaendert = await service.Update(angelegt.Id, new UpdateInstrumentenzuordnungDto { Stimme = Feld<int?>.Mit(2) });
        Assert.That(geaendert.Stimme, Is.EqualTo(2));
    }

    // Kein Feld dieser Zuordnung ist nullbar (siehe UpdateInstrumentenzuordnungDto) - ein
    // gesetztes null muss deshalb ueberall 400 liefern statt die Spalte zu loeschen.
    // `[FeldPflicht]` wertet aber nur ueber die ASP.NET-Modellbindung aus, nicht bei einem
    // direkten Serviceaufruf ohne HTTP-Pipeline - der Wire-Test dafuer steht deshalb in
    // InstrumentenzuordnungenControllerTests (Patch_mit_stimme_null_liefert_400), analog zu
    // KundenControllerTests.Patch_mit_status_null_liefert_400 aus Stapel 1.

    // instrumentenzuordnungen.service.spec.ts: "throws NotFoundException when deleting a non-existent Instrumentenzuordnung"
    [Test]
    public void Loeschen_einer_unbekannten_Zuordnung_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Delete(9999))!.StatusCode, Is.EqualTo(404));

    // instrumentenzuordnungen.service.spec.ts: "deletes an existing Instrumentenzuordnung"
    [Test]
    public async Task Loescht_eine_bestehende_Zuordnung()
    {
        var angelegt = await service.Create(mitgliedId, new CreateInstrumentenzuordnungDto { VortragsartId = vortragsartId, InstrumententypId = instrumententypId, Stimme = 1 });
        await service.Delete(angelegt.Id);
        Assert.That(await service.FindAllForMitglied(mitgliedId), Is.Empty);
    }
}
