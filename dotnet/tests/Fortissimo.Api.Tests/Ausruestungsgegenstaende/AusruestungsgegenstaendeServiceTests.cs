using Fortissimo.Api.Ausruestungsgegenstaende;
using Fortissimo.Api.Common;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Shared.Ausruestungsgegenstaende;
using Fortissimo.Shared.Json;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Ausruestungsgegenstaende;

public class AusruestungsgegenstaendeServiceTests
{
    private FortissimoDbContext db = null!;
    private AusruestungsgegenstaendeService service = null!;
    private int ausruestungstypId;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("ausruestungsgegenstaende");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        ausruestungstypId = (await db.StammdatenWerte.SingleAsync(w => w.Kategorie.Key == "ausruestungstypen" && w.Wert == "Regenjacke")).Id;
        service = new AusruestungsgegenstaendeService(new AusruestungsgegenstaendeRepository(db));
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    // ausruestungsgegenstaende.service.spec.ts: "lists all Ausrüstungsgegenstände"
    [Test]
    public async Task Listet_alle_Ausruestungsgegenstaende()
    {
        await service.Create(new CreateAusruestungsgegenstandDto { AusruestungstypId = ausruestungstypId, Inventarnummer = "INV-1" });
        var alle = await service.FindAll();
        Assert.That(alle.Select(a => a.Inventarnummer), Does.Contain("INV-1"));
    }

    // ausruestungsgegenstaende.service.spec.ts: "throws NotFoundException when fetching a non-existent Ausrüstungsgegenstand"
    [Test]
    public void Unbekannter_Ausruestungsgegenstand_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.FindById(9999))!.StatusCode, Is.EqualTo(404));

    // ausruestungsgegenstaende.service.spec.ts: "creates an Ausrüstungsgegenstand and converts date strings"
    [Test]
    public async Task Legt_einen_Ausruestungsgegenstand_an_und_wandelt_Datumsangaben_um()
    {
        var a = await service.Create(new CreateAusruestungsgegenstandDto { AusruestungstypId = ausruestungstypId, Anschaffungsdatum = new DateTime(2026, 1, 15) });
        Assert.That(a.AusruestungstypId, Is.EqualTo(ausruestungstypId));
        Assert.That(a.Anschaffungsdatum, Is.EqualTo(new DateTime(2026, 1, 15)));
        Assert.That(a.Ausgemustert, Is.False);
    }

    // ausruestungsgegenstaende.service.spec.ts: "throws NotFoundException when updating a non-existent Ausrüstungsgegenstand"
    [Test]
    public void Aendern_eines_unbekannten_Ausruestungsgegenstands_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, new UpdateAusruestungsgegenstandDto()))!.StatusCode, Is.EqualTo(404));

    // ausruestungsgegenstaende.service.spec.ts: "updates an existing Ausrüstungsgegenstand and allows clearing optional fields via null"
    [Test]
    public async Task Aendern_erlaubt_das_Loeschen_optionaler_Felder_ueber_null()
    {
        var angelegt = await service.Create(new CreateAusruestungsgegenstandDto
        {
            AusruestungstypId = ausruestungstypId, Auspraegung = "Groesse M", Inventarnummer = "INV-2",
            Anschaffungsdatum = new DateTime(2020, 1, 1), AnschaffungspreisCent = 5000, Ausgabedatum = new DateTime(2021, 1, 1),
        });

        var geaendert = await service.Update(angelegt.Id, new UpdateAusruestungsgegenstandDto
        {
            Auspraegung = Feld<string>.Mit(null), Inventarnummer = Feld<string>.Mit(null),
            Anschaffungsdatum = Feld<DateTime?>.Mit(null), AnschaffungspreisCent = Feld<int?>.Mit(null),
            AusgegebenAnMitgliedId = Feld<int?>.Mit(null), Ausgabedatum = Feld<DateTime?>.Mit(null),
        });

        Assert.Multiple(() =>
        {
            Assert.That(geaendert.Auspraegung, Is.Null);
            Assert.That(geaendert.Inventarnummer, Is.Null);
            Assert.That(geaendert.Anschaffungsdatum, Is.Null);
            Assert.That(geaendert.AnschaffungspreisCent, Is.Null);
            Assert.That(geaendert.AusgegebenAnMitgliedId, Is.Null);
            Assert.That(geaendert.Ausgabedatum, Is.Null);
        });
    }

    // AusruestungstypId ist ein Pflicht-Fremdschluessel (NOT NULL) - anders als die TS-Vorlage
    // (die ein gesetztes null unkommentiert an Prisma durchreicht und dort abstuerzt) lehnt
    // die C#-Fassung das sauber mit 400 ab (siehe FeldPflicht in UpdateAusruestungsgegenstandDto).
    // `[FeldPflicht]` wertet aber nur ueber die ASP.NET-Modellbindung aus, nicht bei einem
    // direkten Serviceaufruf ohne HTTP-Pipeline - der Wire-Test dafuer steht deshalb in
    // AusruestungsgegenstaendeControllerTests (Patch_mit_ausruestungstypId_null_liefert_400).

    // Ausgemustert ist NOT NULL mit DB-Default false, aber ein reiner Umschalter ohne
    // fachliche Bedeutung eines expliziten null - ein gesetztes null wird deshalb wie bei
    // ProbenreihenRepository.Update stillschweigend uebergangen statt 400 zu liefern.
    [Test]
    public async Task Ausgemustert_null_wird_uebergangen()
    {
        var angelegt = await service.Create(new CreateAusruestungsgegenstandDto { AusruestungstypId = ausruestungstypId, Ausgemustert = true });
        var geaendert = await service.Update(angelegt.Id, new UpdateAusruestungsgegenstandDto { Ausgemustert = Feld<bool?>.Mit(null) });
        Assert.That(geaendert.Ausgemustert, Is.True);
    }
}
