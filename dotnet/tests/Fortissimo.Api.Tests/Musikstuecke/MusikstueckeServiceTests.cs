using Fortissimo.Api.Common;
using Fortissimo.Api.Musikstuecke;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Musikstuecke;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Musikstuecke;

public class MusikstueckeServiceTests
{
    private FortissimoDbContext db = null!;
    private MusikstueckeService service = null!;
    private int marschId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("musikstuecke");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        marschId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "vortragsarten" && w.Wert == "Marsch")).Id;
        service = new MusikstueckeService(new MusikstueckeRepository(db));
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    // musikstuecke.service.spec.ts: "lists all Musikstücke"
    [Test]
    public async Task Listet_alle_Musikstuecke()
    {
        await service.Create(new CreateMusikstueckDto { Titel = "Alte Kameraden", VortragsartId = marschId });
        var alle = await service.FindAll();
        Assert.That(alle.Select(m => m.Titel), Does.Contain("Alte Kameraden"));
    }

    // musikstuecke.service.spec.ts: "throws NotFoundException when fetching a non-existent Musikstück"
    [Test]
    public void Unbekanntes_Musikstueck_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.FindById(9999))!.StatusCode, Is.EqualTo(404));

    // musikstuecke.service.spec.ts: "creates a Musikstück"
    [Test]
    public async Task Legt_ein_Musikstueck_an()
    {
        var m = await service.Create(new CreateMusikstueckDto { Titel = "Alte Kameraden", VortragsartId = marschId });
        Assert.That(m.Titel, Is.EqualTo("Alte Kameraden"));
        Assert.That(m.VortragsartId, Is.EqualTo(marschId));
        Assert.That(m.Repertoire, Is.False);
    }

    [Test]
    public async Task Titel_wird_getrimmt()
    {
        var m = await service.Create(new CreateMusikstueckDto { Titel = "  Alte Kameraden  ", VortragsartId = marschId });
        Assert.That(m.Titel, Is.EqualTo("Alte Kameraden"));
    }

    // musikstuecke.service.spec.ts: "throws NotFoundException when updating a non-existent Musikstück"
    [Test]
    public void Aendern_eines_unbekannten_Musikstuecks_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, new UpdateMusikstueckDto()))!.StatusCode, Is.EqualTo(404));

    // musikstuecke.service.spec.ts: "updates an existing Musikstück and allows clearing optional fields via null"
    [Test]
    public async Task Aendern_erlaubt_das_Loeschen_optionaler_Felder_ueber_null()
    {
        var angelegt = await service.Create(new CreateMusikstueckDto { Titel = "Alte Kameraden", Komponist = "Carl Teike", VortragsartId = marschId });
        var geaendert = await service.Update(angelegt.Id, new UpdateMusikstueckDto { Komponist = Feld<string>.Mit(null) });
        Assert.That(geaendert.Komponist, Is.Null);
    }
}
