using Fortissimo.Api.Common;
using Fortissimo.Api.Probenreihen;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Probenreihen;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Probenreihen;

public class ProbenreihenServiceTests
{
    private FortissimoDbContext db = null!;
    private ProbenreihenService service = null!;

    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("probenreihen", mitSeed: false);

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        service = new ProbenreihenService(new ProbenreihenRepository(db));
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    // probenreihen.service.spec.ts: "lists all Probenreihen"
    [Test]
    public async Task Listet_alle_Probenreihen()
    {
        await service.Create(new CreateProbenreiheDto { Wert = "Hauptprobe", Wochentag = 2, Startzeit = "19:00", Endzeit = "21:00" });
        var alle = await service.FindAll();
        Assert.That(alle.Select(p => p.Wert), Does.Contain("Hauptprobe"));
    }

    // probenreihen.service.spec.ts: "creates a Probenreihe"
    [Test]
    public async Task Legt_eine_Probenreihe_mit_den_angegebenen_Feldern_an()
    {
        var p = await service.Create(new CreateProbenreiheDto { Wert = "Hauptprobe", Wochentag = 2, Startzeit = "19:00", Endzeit = "21:00" });
        Assert.That(p.Wert, Is.EqualTo("Hauptprobe"));
        Assert.That(p.Wochentag, Is.EqualTo(2));
        Assert.That(p.Startzeit, Is.EqualTo("19:00"));
        Assert.That(p.Endzeit, Is.EqualTo("21:00"));
        Assert.That(p.Probenort, Is.Null);
        Assert.That(p.Sortierung, Is.EqualTo(0));
        Assert.That(p.Aktiv, Is.True);
    }

    // probenreihen.service.spec.ts: "throws NotFoundException when updating a non-existent Probenreihe"
    [Test]
    public void Aendern_einer_unbekannten_Probenreihe_ist_404() =>
        Assert.That(Assert.ThrowsAsync<HttpFehler>(() => service.Update(9999, new UpdateProbenreiheDto()))!.StatusCode, Is.EqualTo(404));

    // probenreihen.service.spec.ts: "updates an existing Probenreihe"
    [Test]
    public async Task Aendert_eine_bestehende_Probenreihe()
    {
        var angelegt = await service.Create(new CreateProbenreiheDto { Wert = "Hauptprobe" });
        var geaendert = await service.Update(angelegt.Id, new UpdateProbenreiheDto { Aktiv = Feld<bool?>.Mit(false) });
        Assert.That(geaendert.Aktiv, Is.False);
        Assert.That(geaendert.Wert, Is.EqualTo("Hauptprobe"));
    }

    [Test]
    public async Task Wert_wird_getrimmt()
    {
        var angelegt = await service.Create(new CreateProbenreiheDto { Wert = "  Hauptprobe  " });
        Assert.That(angelegt.Wert, Is.EqualTo("Hauptprobe"));
    }

    // Review-Fund (Stapel 1): Wochentag/Startzeit/Endzeit/Probenort sind echte
    // Nullable-Spalten (Prisma Int?/String?) - ein per PATCH explizit auf null gesetztes
    // Feld muss die Spalte tatsaechlich leeren, wie es die noch lebende TS-Fassung tut
    // (class-validators @IsOptional() laesst dort auch null durch), statt es wie
    // Sortierung/Aktiv (beide NOT NULL) stillschweigend zu uebergehen. Gleiche Form wie
    // KundenServiceTests.Nullbare_Felder_lassen_sich_wieder_loeschen.
    [Test]
    public async Task Nullbare_Felder_lassen_sich_wieder_loeschen()
    {
        var angelegt = await service.Create(new CreateProbenreiheDto
        { Wert = "Hauptprobe", Wochentag = 3, Startzeit = "19:00", Endzeit = "21:00", Probenort = "Vereinsheim" });

        var geaendert = await service.Update(angelegt.Id, new UpdateProbenreiheDto
        {
            Wochentag = Feld<int?>.Mit(null), Startzeit = Feld<string>.Mit(null),
            Endzeit = Feld<string>.Mit(null), Probenort = Feld<string>.Mit(null),
        });

        Assert.That(geaendert.Wochentag, Is.Null);
        Assert.That(geaendert.Startzeit, Is.Null);
        Assert.That(geaendert.Endzeit, Is.Null);
        Assert.That(geaendert.Probenort, Is.Null);
    }

    // Sortierung/Aktiv sind dagegen NOT NULL mit DB-Default - ein explizites null bleibt
    // wie bei UpdateUserDto.Aktiv folgenlos statt die Spalte zu beschaedigen.
    [Test]
    public async Task Explizites_null_bei_Sortierung_und_Aktiv_wird_uebergangen()
    {
        var angelegt = await service.Create(new CreateProbenreiheDto { Wert = "Hauptprobe", Sortierung = 3 });
        var geaendert = await service.Update(angelegt.Id, new UpdateProbenreiheDto
        { Sortierung = Feld<int?>.Mit(null), Aktiv = Feld<bool?>.Mit(null) });
        Assert.That(geaendert.Sortierung, Is.EqualTo(3));
        Assert.That(geaendert.Aktiv, Is.True);
    }
}
