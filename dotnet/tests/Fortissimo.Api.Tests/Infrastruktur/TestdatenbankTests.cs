using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Infrastruktur;

/// Beweist die Zusagen von Testdatenbank: Geschriebene Zeilen sind im naechsten Test
/// nicht mehr da, die Ids fangen wieder bei eins an, und der Stammdaten-Bestand ist da
/// oder eben nicht - je nachdem, was die Klasse angefordert hat. Genau das leistete
/// vorher eine frische Datenbank je Testmethode.
///
/// Geprueft wird an `Instrumententypen`: Die Tabelle fuellt der Seed nicht, ihr Zustand
/// haengt also allein am Zuruecksetzen. An `Terminarten` liesse sich das nicht pruefen -
/// dort legt der Seed sieben Zeilen an.
public class TestdatenbankTests
{
    private Testdatenbank mitSeed = null!;
    private Testdatenbank ohneSeed = null!;
    private FortissimoDbContext db = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup()
    {
        mitSeed = await Testdatenbank.Anlegen("testdatenbank-seed");
        ohneSeed = await Testdatenbank.Anlegen("testdatenbank-leer", mitSeed: false);
    }

    [SetUp]
    public async Task Setup() => db = await mitSeed.Zuruecksetzen();

    [OneTimeTearDown]
    public void EinmalTeardown()
    {
        mitSeed.Dispose();
        ohneSeed.Dispose();
    }

    /// Beide Tests schreiben denselben Instrumententyp. Liefe das Zuruecksetzen nicht,
    /// saehe der zweite eine zweite Zeile und eine hoehere Id - egal in welcher
    /// Reihenfolge NUnit sie ausfuehrt.
    [Test]
    public async Task Erster_Test_sieht_eine_leere_Tabelle() => await NurEinInstrumententyp();

    [Test]
    public async Task Zweiter_Test_sieht_ebenfalls_eine_leere_Tabelle() => await NurEinInstrumententyp();

    private async Task NurEinInstrumententyp()
    {
        Assert.That(await db.Instrumententypen.CountAsync(), Is.Zero, "Die Tabelle war nicht leer.");
        var t = new Instrumententyp { Wert = "Piccolo" };
        db.Instrumententypen.Add(t);
        await db.SaveChangesAsync();
        Assert.That(t.Id, Is.EqualTo(1), "Die Sequenz wurde nicht zurueckgesetzt.");
    }

    /// Der Seed muss nach jedem Leeren wieder da sein - zwanzig der vierundzwanzig
    /// Testklassen bauen darauf auf.
    [Test]
    public async Task Stammdaten_sind_nach_dem_Zuruecksetzen_wieder_vorhanden()
    {
        Assert.That(await db.StammdatenWerte.Where(w => w.Kategorie.Key == "mitgliedsstatus").AnyAsync(), Is.True);
        Assert.That(await db.Users.AnyAsync(u => u.Email == "admin@test.local"), Is.True);
        Assert.That(await db.Terminarten.CountAsync(), Is.EqualTo(7));
    }

    /// Die vier Klassen ohne bisherigen Seed-Aufruf muessen ihre Fixture unveraendert
    /// behalten: TerminartenServiceTests legt selbst eine Terminart "Hochzeit" an, die der
    /// Seed bereits enthaelt. Bedingungsloses Saeen haette diese Klassen umgeworfen.
    [Test]
    public async Task Ohne_Seed_bleibt_die_Datenbank_leer()
    {
        var leer = await ohneSeed.Zuruecksetzen();
        Assert.That(await leer.Terminarten.AnyAsync(), Is.False);
        Assert.That(await leer.Users.AnyAsync(), Is.False);
    }
}
