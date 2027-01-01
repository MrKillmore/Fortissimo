using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Demodaten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Tests.Demodaten;

/// Das öffentliche Demosystem setzt sich alle zwei Stunden zurück.
///
/// **Warum:** Seine Zugangsdaten stehen in der Broschüre. Wer sich anmeldet, kann alles
/// tun, was ein Administrator kann — Mitglieder löschen, Unsinn eintragen, das Passwort
/// ändern und damit den nächsten Besucher aussperren. Der Nutzer am 2026-09-18: „so werden
/// Teständerungen etc. dauerhaft unmöglich und überschrieben."
///
/// Der Test macht deshalb genau das kaputt, was ein Besucher kaputt machen würde, und
/// prüft danach den Ausgangszustand — nicht nur, dass „irgendetwas" dasteht.
public class RuecksetzungTests
{
    private Testdatenbank datenbank = null!;
    private FortissimoDbContext db = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("ruecksetzung");

    [SetUp]
    public async Task Setup() => db = await datenbank.Zuruecksetzen();

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    [Test]
    public async Task Was_ein_Besucher_anrichtet_ist_nach_dem_Zuruecksetzen_weg()
    {
        await new Demobestand(db).Erzeuge(CancellationToken.None);

        var mitglieder = await db.Mitglieder.CountAsync();
        var termine = await db.Termine.CountAsync();
        var zusagen = await db.TerminZusagen.CountAsync();

        // Der Besucher richtet an, was ein Besucher anrichten kann.
        await db.TerminZusagen.Where(z => z.Id % 3 == 0).ExecuteDeleteAsync();
        await db.Users.ExecuteUpdateAsync(s => s.SetProperty(u => u.Email, "gekapert@example.org"));
        await db.Mitglieder.Where(m => m.Id % 5 == 0)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Nachname, "GELÖSCHT"));
        db.Add(new Kunde { Name = "Erfundener Auftrag des Besuchers" });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        Assert.That(await db.TerminZusagen.CountAsync(), Is.LessThan(zusagen), "der Testaufbau muss etwas kaputt gemacht haben");

        await Ruecksetzung.Fuehre(db, datenbank.Verbindung, "demo@musterstadt.example", "musterstadt", CancellationToken.None);

        Assert.Multiple(async () =>
        {
            Assert.That(await db.Mitglieder.CountAsync(), Is.EqualTo(mitglieder));
            Assert.That(await db.Termine.CountAsync(), Is.EqualTo(termine));
            Assert.That(await db.TerminZusagen.CountAsync(), Is.EqualTo(zusagen));
            Assert.That(await db.Mitglieder.CountAsync(m => m.Nachname == "GELÖSCHT"), Is.EqualTo(0));
            Assert.That(await db.Kunden.CountAsync(k => k.Name == "Erfundener Auftrag des Besuchers"), Is.EqualTo(0));
            Assert.That(await db.Users.CountAsync(u => u.Email == "demo@musterstadt.example"), Is.EqualTo(1),
                "auch ein geändertes Konto muss zurückkommen - sonst sperrt der erste Besucher alle folgenden aus");
            Assert.That(await db.Users.CountAsync(u => u.Email == "gekapert@example.org"), Is.EqualTo(0));
        });
    }

    /// Die Migrationshistorie bleibt stehen. Wäre sie mit geleert, hielte die Datenbank
    /// sich beim nächsten Start für unmigriert und spielte alles erneut ein.
    [Test]
    public async Task Die_Migrationshistorie_ueberlebt_das_Zuruecksetzen()
    {
        var vorher = (await db.Database.GetAppliedMigrationsAsync()).Count();

        await Ruecksetzung.Fuehre(db, datenbank.Verbindung, "demo@musterstadt.example", "musterstadt", CancellationToken.None);

        Assert.That((await db.Database.GetAppliedMigrationsAsync()).Count(), Is.EqualTo(vorher));
    }

    /// Zweimal zurücksetzen ergibt zweimal dasselbe - der Zufall des Demobestands hat
    /// einen festen Startwert, und das Zurücksetzen darf daran nichts ändern.
    [Test]
    public async Task Zweimal_zuruecksetzen_ergibt_denselben_Verein()
    {
        await Ruecksetzung.Fuehre(db, datenbank.Verbindung, "demo@musterstadt.example", "musterstadt", CancellationToken.None);
        var ersteNamen = await db.Mitglieder.OrderBy(m => m.Mitgliedsnummer)
            .Select(m => m.Vorname + " " + m.Nachname).ToListAsync();

        await Ruecksetzung.Fuehre(db, datenbank.Verbindung, "demo@musterstadt.example", "musterstadt", CancellationToken.None);
        var zweiteNamen = await db.Mitglieder.OrderBy(m => m.Mitgliedsnummer)
            .Select(m => m.Vorname + " " + m.Nachname).ToListAsync();

        Assert.That(zweiteNamen, Is.EqualTo(ersteNamen));
    }
}
