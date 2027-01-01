using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Zeitplan;

/// <summary>
/// Prüft die Tabelle, in der die Überschreibungen der Laufoptionen stehen, gegen eine echte Datenbank.
/// </summary>
public class ZeitplanOptionTabelleTests
{
    private Testdatenbank datenbank = null!;
    private FortissimoDbContext db = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("zeitplan-optionen", mitSeed: false);

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    [SetUp]
    public async Task Setup() => db = await datenbank.Zuruecksetzen();

    /// <summary>Zwei Optionen eines Laufs lassen sich speichern und lesen.</summary>
    [Test]
    public async Task Zwei_Optionen_eines_Laufs_lassen_sich_speichern_und_lesen()
    {
        db.Zeitplanoptionen.AddRange(
            new Zeitplanoption { Lauf = "erinnerungen", Option = "abstandWeit", Wert = 10 },
            new Zeitplanoption { Lauf = "erinnerungen", Option = "grenzeOben", Wert = 60 });
        await db.SaveChangesAsync();

        var gelesen = await db.Zeitplanoptionen.AsNoTracking().OrderBy(o => o.Option).ToListAsync();

        Assert.That(gelesen.Select(o => (o.Option, o.Wert)), Is.EqualTo(new[] { ("abstandWeit", 10), ("grenzeOben", 60) }));
    }

    /// <summary>Dieselbe Option desselben Laufs kommt nur einmal vor.</summary>
    [Test]
    public async Task Doppelter_Schluessel_wird_abgewiesen()
    {
        db.Zeitplanoptionen.Add(new Zeitplanoption { Lauf = "erinnerungen", Option = "abstandWeit", Wert = 10 });
        await db.SaveChangesAsync();

        // Der Änderungsverfolger kennt die erste Zeile; erst ohne ihn entscheidet die Datenbank.
        db.ChangeTracker.Clear();
        db.Zeitplanoptionen.Add(new Zeitplanoption { Lauf = "erinnerungen", Option = "abstandWeit", Wert = 11 });

        Assert.That(async () => await db.SaveChangesAsync(), Throws.InstanceOf<DbUpdateException>());
    }
}
