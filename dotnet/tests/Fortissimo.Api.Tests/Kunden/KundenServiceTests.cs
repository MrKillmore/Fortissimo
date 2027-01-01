using Fortissimo.Api.Common;
using Fortissimo.Api.Kunden;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Kunden;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Kunden;

public class KundenServiceTests
{
    private FortissimoDbContext db = null!;
    private KundenService service = null!;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("kunden", mitSeed: false);

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        service = new KundenService(new KundenRepository(db));
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    // kunden.service.spec.ts: "lists all Kunden"
    [Test]
    public async Task Listet_alle_Kunden()
    {
        await service.Create(new CreateKundeDto { Name = "Test-Kunde" });
        var alle = await service.FindAll();
        Assert.That(alle.Select(k => k.Name), Does.Contain("Test-Kunde"));
    }

    // kunden.service.spec.ts: "throws NotFoundException for a missing Kunde"
    [Test]
    public void Unbekannter_Kunde_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.FindById(9999))!.StatusCode, Is.EqualTo(404));

    // kunden.service.spec.ts: "creates a Kunde"
    [Test]
    public async Task Legt_einen_Kunden_mit_Default_Status_an()
    {
        var k = await service.Create(new CreateKundeDto { Name = "Test-Kunde" });
        Assert.That(k.Name, Is.EqualTo("Test-Kunde"));
        Assert.That(k.Status, Is.EqualTo(KundeStatus.ERSTANFRAGE));
    }

    // kunden.service.spec.ts: "throws NotFoundException when updating a missing Kunde"
    [Test]
    public void Aendern_eines_unbekannten_Kunden_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, new UpdateKundeDto()))!.StatusCode, Is.EqualTo(404));

    // kunden.service.spec.ts: "updates an existing Kunde including status"
    [Test]
    public async Task Aendern_aktualisiert_auch_den_Status()
    {
        var angelegt = await service.Create(new CreateKundeDto { Name = "Test-Kunde" });
        var geaendert = await service.Update(angelegt.Id, new UpdateKundeDto { Status = Feld<KundeStatus?>.Mit(KundeStatus.KUNDE) });
        Assert.That(geaendert.Status, Is.EqualTo(KundeStatus.KUNDE));
    }

    // Anders als bei Probenreihe.Wochentag ist Kunde.Email in der TS-Vorlage `string | null`
    // typisiert - ein bereits gesetztes Feld muss sich wieder loeschen lassen.
    [Test]
    public async Task Nullbare_Felder_lassen_sich_wieder_loeschen()
    {
        var angelegt = await service.Create(new CreateKundeDto { Name = "Test-Kunde", Email = "kontakt@example.org", Ansprechpartner = "Max" });
        var geaendert = await service.Update(angelegt.Id, new UpdateKundeDto { Email = Feld<string>.Mit(null), Ansprechpartner = Feld<string>.Mit(null) });
        Assert.That(geaendert.Email, Is.Null);
        Assert.That(geaendert.Ansprechpartner, Is.Null);
    }
}
