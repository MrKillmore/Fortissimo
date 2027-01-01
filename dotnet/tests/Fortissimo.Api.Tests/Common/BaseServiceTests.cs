using Fortissimo.Api.Common;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Kunden;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Common;

/// Ein Service auf BaseService-Basis, an dem sich das Grundgeruest pruefen laesst.
/// Er bildet KundenService nach - dasselbe Mapping, dieselbe Teilaktualisierung, und seit
/// v3.1.31 auch in derselben Schreibweise. Vorher lief er ueber einen Helfer, den sonst
/// nichts im Backend benutzte; wer sich am Testdouble orientierte, lernte eine Form, die
/// es in der Anwendung gar nicht gab (Befund B1).
public sealed class TestKundenService(GenericRepository<Kunde, int> repository)
    : BaseService<Kunde, KundeDto, CreateKundeDto, UpdateKundeDto, int>(repository)
{
    protected override string Bezeichnung => "Kunde";

    protected override KundeDto Zu(Kunde k) => new(
        k.Id, k.AltId, k.Name, k.Status, k.Ansprechpartner, k.Strasse, k.Plz, k.Ort, k.Telefon, k.Email,
        k.StandardAuftrittsort, k.StandardAuftrittsortUhrzeit, k.StandardTreffpunkt, k.StandardTreffpunktUhrzeit,
        k.StandardAblaufplan, k.StandardDauerGesamtMinuten, k.StandardDauerAuftrittMinuten, k.CreatedAt);

    protected override Kunde Auf(CreateKundeDto dto) => new()
    {
        Name = dto.Name, Ansprechpartner = dto.Ansprechpartner, Strasse = dto.Strasse, Plz = dto.Plz, Ort = dto.Ort,
        Telefon = dto.Telefon, Email = dto.Email, StandardAuftrittsort = dto.StandardAuftrittsort,
        StandardAuftrittsortUhrzeit = dto.StandardAuftrittsortUhrzeit, StandardTreffpunkt = dto.StandardTreffpunkt,
        StandardTreffpunktUhrzeit = dto.StandardTreffpunktUhrzeit, StandardAblaufplan = dto.StandardAblaufplan,
        StandardDauerGesamtMinuten = dto.StandardDauerGesamtMinuten,
        StandardDauerAuftrittMinuten = dto.StandardDauerAuftrittMinuten,
    };

    protected override Task Uebernehmen(Kunde k, UpdateKundeDto dto)
    {
        if (dto.Name.Gesetzt) k.Name = dto.Name.Wert!;
        if (dto.Status.Gesetzt) k.Status = dto.Status.Wert!.Value;
        if (dto.Ansprechpartner.Gesetzt) k.Ansprechpartner = dto.Ansprechpartner.Wert;
        if (dto.Strasse.Gesetzt) k.Strasse = dto.Strasse.Wert;
        if (dto.Plz.Gesetzt) k.Plz = dto.Plz.Wert;
        if (dto.Ort.Gesetzt) k.Ort = dto.Ort.Wert;
        if (dto.Telefon.Gesetzt) k.Telefon = dto.Telefon.Wert;
        if (dto.Email.Gesetzt) k.Email = dto.Email.Wert;
        if (dto.StandardAuftrittsort.Gesetzt) k.StandardAuftrittsort = dto.StandardAuftrittsort.Wert;
        if (dto.StandardAuftrittsortUhrzeit.Gesetzt) k.StandardAuftrittsortUhrzeit = dto.StandardAuftrittsortUhrzeit.Wert;
        if (dto.StandardTreffpunkt.Gesetzt) k.StandardTreffpunkt = dto.StandardTreffpunkt.Wert;
        if (dto.StandardTreffpunktUhrzeit.Gesetzt) k.StandardTreffpunktUhrzeit = dto.StandardTreffpunktUhrzeit.Wert;
        if (dto.StandardAblaufplan.Gesetzt) k.StandardAblaufplan = dto.StandardAblaufplan.Wert;
        if (dto.StandardDauerGesamtMinuten.Gesetzt) k.StandardDauerGesamtMinuten = dto.StandardDauerGesamtMinuten.Wert;
        if (dto.StandardDauerAuftrittMinuten.Gesetzt) k.StandardDauerAuftrittMinuten = dto.StandardDauerAuftrittMinuten.Wert;
        return Task.CompletedTask;
    }
}

public class BaseServiceTests
{
    private FortissimoDbContext db = null!;
    private TestKundenService service = null!;
    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("base-service");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        service = new TestKundenService(new GenericRepository<Kunde, int>(db));
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    [Test]
    public async Task FindAll_gibt_leere_Liste_bei_keinen_Daten()
    {
        Assert.That(await service.FindAll(), Is.Empty);
    }

    [Test]
    public async Task FindAll_gibt_alle_Kunden_als_Dto_zurueck()
    {
        db.Kunden.Add(new Kunde { Name = "Firma A", Status = KundeStatus.KUNDE });
        db.Kunden.Add(new Kunde { Name = "Firma B", Status = KundeStatus.ERSTANFRAGE });
        await db.SaveChangesAsync();

        var alle = await service.FindAll();
        Assert.That(alle, Has.Count.EqualTo(2));
        Assert.That(alle.Select(k => k.Name), Does.Contain("Firma A").And.Contain("Firma B"));
    }

    [Test]
    public async Task FindById_gibt_existierenden_Kunden_zurueck()
    {
        var kunde = new Kunde { Name = "TestKunde", Status = KundeStatus.KUNDE };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();

        var dto = await service.FindById(kunde.Id);
        Assert.That(dto.Name, Is.EqualTo("TestKunde"));
        Assert.That(dto.Status, Is.EqualTo(KundeStatus.KUNDE));
    }

    [Test]
    public void FindById_wirft_404_bei_unbekannter_ID()
    {
        var ex = Assert.ThrowsAsync<HttpFehler>(async () => await service.FindById(9999));
        Assert.That(ex!.StatusCode, Is.EqualTo(404));
        Assert.That(ex.Message, Is.EqualTo("Kunde 9999 existiert nicht"));
    }

    [Test]
    public async Task Create_erstellt_und_mappt_zu_Dto()
    {
        var erstellt = await service.Create(new CreateKundeDto
        {
            Name = "NeueFirma",
            Email = "test@example.com",
        });

        Assert.That(erstellt.Id, Is.GreaterThan(0));
        Assert.That(erstellt.Name, Is.EqualTo("NeueFirma"));
        Assert.That(erstellt.Email, Is.EqualTo("test@example.com"));

        db.ChangeTracker.Clear();
        var geladen = await service.FindById(erstellt.Id);
        Assert.That(geladen.Name, Is.EqualTo("NeueFirma"));
    }

    [Test]
    public async Task Update_aktualisiert_Kunden()
    {
        var kunde = new Kunde { Name = "Alt", Status = KundeStatus.KUNDE };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();

        var aktualisiert = await service.Update(kunde.Id, new UpdateKundeDto
        {
            Name = Feld<string>.Mit("Neu"),
            Email = Feld<string>.Mit("neu@example.com"),
        });

        Assert.That(aktualisiert.Name, Is.EqualTo("Neu"));
        Assert.That(aktualisiert.Email, Is.EqualTo("neu@example.com"));

        db.ChangeTracker.Clear();
        var geladen = await service.FindById(kunde.Id);
        Assert.That(geladen.Name, Is.EqualTo("Neu"));
    }

    // Ein nicht gesetztes Feld bleibt unangetastet, ein gesetztes null loescht - das ist
    // die Unterscheidung, die Feld<T> ueberhaupt erst traegt.
    [Test]
    public async Task Update_uebergeht_nicht_gesetzte_und_loescht_gesetzte_Nullwerte()
    {
        var kunde = new Kunde { Name = "Alt", Status = KundeStatus.KUNDE, Telefon = "0421", Ort = "Bremen" };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();

        var aktualisiert = await service.Update(kunde.Id, new UpdateKundeDto
        {
            Telefon = Feld<string>.Mit(null),
        });

        Assert.That(aktualisiert.Telefon, Is.Null);
        Assert.That(aktualisiert.Ort, Is.EqualTo("Bremen"));
        Assert.That(aktualisiert.Name, Is.EqualTo("Alt"));
    }

    [Test]
    public void Update_wirft_404_bei_unbekannter_ID()
    {
        var ex = Assert.ThrowsAsync<HttpFehler>(async () => await service.Update(9999, new UpdateKundeDto()));
        Assert.That(ex!.StatusCode, Is.EqualTo(404));
    }

    [Test]
    public async Task Delete_loescht_Kunden()
    {
        var kunde = new Kunde { Name = "ZuLoeschen", Status = KundeStatus.KUNDE };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();

        await service.Delete(kunde.Id);

        db.ChangeTracker.Clear();
        Assert.That(await db.Kunden.AnyAsync(k => k.Id == kunde.Id), Is.False);
    }

    [Test]
    public void Delete_wirft_404_bei_unbekannter_ID()
    {
        var ex = Assert.ThrowsAsync<HttpFehler>(async () => await service.Delete(9999));
        Assert.That(ex!.StatusCode, Is.EqualTo(404));
    }

    [Test]
    public async Task FindAll_und_Create_unabhaengig()
    {
        var anzahlVorher = (await service.FindAll()).Count;

        await service.Create(new CreateKundeDto { Name = "Unabhaengig" });

        var alleNachher = await service.FindAll();
        Assert.That(alleNachher, Has.Count.EqualTo(anzahlVorher + 1));
        Assert.That(alleNachher.Any(k => k.Name == "Unabhaengig"), Is.True);
    }
}
