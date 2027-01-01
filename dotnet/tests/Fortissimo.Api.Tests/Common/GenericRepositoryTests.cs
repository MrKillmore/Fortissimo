using Fortissimo.Api.Common;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Common;

public class GenericRepositoryTests
{
    /// GetDbSet ist geschuetzt - es ist der Zugang der erbenden Repositories zu ihrer
    /// Tabelle, nicht oeffentliche Flaeche. Getestet wird er darum so, wie er benutzt wird:
    /// aus einem erbenden Repository heraus.
    private sealed class KundenTestRepository(FortissimoDbContext db) : GenericRepository<Kunde, int>(db)
    {
        public DbSet<Kunde> Tabelle() => GetDbSet();
    }

    private FortissimoDbContext db = null!;
    private KundenTestRepository repository = null!;
    private Testdatenbank datenbank = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("generic-repository");

    [SetUp]
    public async Task Setup()
    {
        db = await datenbank.Zuruecksetzen();
        repository = new KundenTestRepository(db);
    }

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    [Test]
    public async Task FindAll_gibt_leere_Liste_bei_keinen_Daten()
    {
        // Seed legt keine Kunden an - die Liste muss leer sein
        var alle = await repository.FindAll();
        Assert.That(alle, Is.Empty);
    }

    [Test]
    public async Task FindAll_gibt_alle_Kunden_zurueck()
    {
        db.Kunden.Add(new Kunde { Name = "Firma A", Status = KundeStatus.KUNDE });
        db.Kunden.Add(new Kunde { Name = "Firma B", Status = KundeStatus.ERSTANFRAGE });
        await db.SaveChangesAsync();

        var alle = await repository.FindAll();
        Assert.That(alle, Has.Count.EqualTo(2));
        Assert.That(alle.Select(k => k.Name), Does.Contain("Firma A").And.Contain("Firma B"));
    }

    [Test]
    public async Task FindById_gibt_existierenden_Kunden_zurueck()
    {
        var kunde = new Kunde { Name = "TestKunde", Status = KundeStatus.KUNDE };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();

        var gefunden = await repository.FindById(kunde.Id);
        Assert.That(gefunden, Is.Not.Null);
        Assert.That(gefunden.Name, Is.EqualTo("TestKunde"));
    }

    [Test]
    public async Task FindById_gibt_null_bei_unbekannter_ID()
    {
        var gefunden = await repository.FindById(9999);
        Assert.That(gefunden, Is.Null);
    }

    [Test]
    public async Task Create_erstellt_und_persistiert_Kunden()
    {
        var kunde = new Kunde { Name = "NeuerKunde", Status = KundeStatus.KUNDE };
        var erstellt = await repository.Create(kunde);

        Assert.That(erstellt.Id, Is.GreaterThan(0));
        Assert.That(erstellt.Name, Is.EqualTo("NeuerKunde"));

        // Persistenz pruefen: Tracker leeren, damit die Zeile wirklich aus der Datenbank
        // kommt und nicht aus dem Gedaechtnis des Kontexts
        db.ChangeTracker.Clear();
        var geladen = await db.Kunden.SingleOrDefaultAsync(k => k.Id == erstellt.Id);
        Assert.That(geladen, Is.Not.Null);
        Assert.That(geladen.Name, Is.EqualTo("NeuerKunde"));
    }

    [Test]
    public async Task Update_aktualisiert_Kunden()
    {
        var kunde = new Kunde { Name = "Alt", Status = KundeStatus.KUNDE };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();

        var aktualisiert = await repository.Update(kunde.Id, k =>
        {
            k.Name = "Neu";
            k.Status = KundeStatus.ERSTANFRAGE;
            return Task.CompletedTask;
        });

        Assert.That(aktualisiert, Is.Not.Null);
        Assert.That(aktualisiert.Name, Is.EqualTo("Neu"));
        Assert.That(aktualisiert.Status, Is.EqualTo(KundeStatus.ERSTANFRAGE));

        db.ChangeTracker.Clear();
        var geladen = await db.Kunden.SingleAsync(k => k.Id == kunde.Id);
        Assert.That(geladen.Name, Is.EqualTo("Neu"));
    }

    // Das Repository entscheidet nicht ueber den HTTP-Status: es meldet mit null zurueck,
    // dass es die Zeile nicht gab, und ueberlaesst den 404 dem Service.
    [Test]
    public async Task Update_gibt_null_bei_unbekannter_ID()
    {
        var ergebnis = await repository.Update(9999, k =>
        {
            k.Name = "Ignoriert";
            return Task.CompletedTask;
        });

        Assert.That(ergebnis, Is.Null);
    }

    [Test]
    public async Task Delete_loescht_Kunden()
    {
        var kunde = new Kunde { Name = "ZuLoeschen", Status = KundeStatus.KUNDE };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();

        Assert.That(await repository.Delete(kunde.Id), Is.True);

        db.ChangeTracker.Clear();
        Assert.That(await db.Kunden.AnyAsync(k => k.Id == kunde.Id), Is.False);
    }

    [Test]
    public async Task Delete_gibt_falsch_bei_unbekannter_ID()
    {
        Assert.That(await repository.Delete(9999), Is.False);
    }

    [Test]
    public void GetDbSet_gibt_die_Tabelle_der_Entitaet_zurueck()
    {
        Assert.That(repository.Tabelle().EntityType.ClrType, Is.EqualTo(typeof(Kunde)));
    }

    [Test]
    public async Task FindAll_und_Create_unabhaengig()
    {
        var anzahlVorher = (await repository.FindAll()).Count;

        await repository.Create(new Kunde { Name = "Unabhaengig", Status = KundeStatus.KUNDE });

        var alleNachher = await repository.FindAll();
        Assert.That(alleNachher, Has.Count.EqualTo(anzahlVorher + 1));
        Assert.That(alleNachher.Any(k => k.Name == "Unabhaengig"), Is.True);
    }
}
