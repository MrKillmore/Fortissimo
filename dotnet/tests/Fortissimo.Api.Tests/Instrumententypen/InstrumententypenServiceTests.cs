using Fortissimo.Api.Common;
using Fortissimo.Api.Instrumententypen;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Json;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Instrumententypen;

public class InstrumententypenServiceTests
{
    private FortissimoDbContext db = null!;
    private InstrumententypenService service = null!;
    private int marschId, konzertId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("instrumententypen");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        var vortragsarten = await db.StammdatenWerte.Where(w => w.Kategorie.Key == "vortragsarten").ToListAsync();
        marschId = vortragsarten.Single(v => v.Wert == "Marsch").Id;
        konzertId = vortragsarten.Single(v => v.Wert == "Konzert").Id;
        service = new InstrumententypenService(new InstrumententypenRepository(db), db);
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    // instrumententypen.service.spec.ts: "lists all Instrumententypen"
    [Test]
    public async Task Listet_alle_Instrumententypen()
    {
        await service.Create(new CreateInstrumententypDto { Wert = "Piccolo", VortragsartIds = [marschId] });
        var alle = await service.FindAll();
        Assert.That(alle.Select(i => i.Wert), Does.Contain("Piccolo"));
    }

    // instrumententypen.service.spec.ts: "creates an Instrumententyp with the given Vortragsart-Eignung"
    [Test]
    public async Task Legt_einen_Instrumententyp_mit_Vortragsart_Eignung_an()
    {
        var i = await service.Create(new CreateInstrumententypDto { Wert = "Piccolo", VortragsartIds = [marschId, konzertId] });
        Assert.That(i.Wert, Is.EqualTo("Piccolo"));
        Assert.That(i.Vortragsarten.Select(v => v.VortragsartId), Is.EquivalentTo(new[] { marschId, konzertId }));
        Assert.That(i.Vortragsarten, Has.All.Matches<VortragsartZeileDto>(v => v.InstrumententypId == i.Id));
    }

    [Test]
    public void Anlegen_mit_erfundener_Vortragsart_Id_ist_400() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() =>
            service.Create(new CreateInstrumententypDto { Wert = "Piccolo", VortragsartIds = [999999] }))!.StatusCode, Is.EqualTo(400));

    // instrumententypen.service.spec.ts: "throws NotFoundException when updating a non-existent Instrumententyp"
    [Test]
    public void Aendern_eines_unbekannten_Instrumententyps_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, new UpdateInstrumententypDto()))!.StatusCode, Is.EqualTo(404));

    // instrumententypen.service.spec.ts: "updates an existing Instrumententyp, replacing its Vortragsart-Eignung"
    [Test]
    public async Task Aendern_ersetzt_die_Vortragsart_Eignung_vollstaendig()
    {
        var angelegt = await service.Create(new CreateInstrumententypDto { Wert = "Piccolo", VortragsartIds = [marschId, konzertId] });
        var geaendert = await service.Update(angelegt.Id, new UpdateInstrumententypDto
        { Aktiv = Feld<bool?>.Mit(false), VortragsartIds = Feld<List<int>>.Mit([konzertId]) });
        Assert.That(geaendert.Aktiv, Is.False);
        Assert.That(geaendert.Vortragsarten.Select(v => v.VortragsartId), Is.EquivalentTo(new[] { konzertId }));
    }

    // Trap-Regression (Konzept-Merker nested-response-roundtrip-validation-bug): die
    // GET-Form ("vortragsarten": [{instrumententypId, vortragsartId}]) darf sich nicht als
    // PATCH-Rumpf verwenden lassen - das PATCH-DTO kennt nur die flache "vortragsartIds".
    [Test]
    public void Verschachtelte_GET_Form_ist_kein_gueltiges_PATCH_Feld()
    {
        Assert.That(typeof(UpdateInstrumententypDto).GetProperty("Vortragsarten"), Is.Null);
        Assert.That(typeof(UpdateInstrumententypDto).GetProperty("VortragsartIds")!.PropertyType, Is.EqualTo(typeof(Feld<List<int>>)));
    }
}
