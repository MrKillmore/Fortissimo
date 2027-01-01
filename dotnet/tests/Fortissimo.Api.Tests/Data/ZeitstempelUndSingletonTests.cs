using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Fortissimo.Api.Tests.Data;

/// Zwei Zusagen, die bis v3.1.36 nur im Kommentar standen, jetzt aber in der Datenbank:
/// dass `createdAt` in UTC entsteht (D-5) und dass es die Vereinsdaten nur einmal gibt (D-10).
public class ZeitstempelUndSingletonTests
{
    private Testdatenbank datenbank = null!;
    private FortissimoDbContext db = null!;

    [OneTimeSetUp]
    public async Task EinmalSetup() => datenbank = await Testdatenbank.Anlegen("zeitstempel");

    [SetUp]
    public async Task Setup() => db = await datenbank.Zuruecksetzen();

    [OneTimeTearDown]
    public void EinmalTeardown() => datenbank.Dispose();

    /// `createdAt` kommt aus `timezone('utc', now())`, nicht aus `CURRENT_TIMESTAMP`.
    ///
    /// Beide liefern dasselbe, solange der Postgres-Container keine `TZ` gesetzt bekommt -
    /// und genau darauf verliess sich das Schema. Der Test stellt die Sitzungszeitzone
    /// ausdruecklich auf `Europe/Berlin` und schreibt dann eine Zeile: Mit
    /// `CURRENT_TIMESTAMP` laege der Wert im Sommer zwei Stunden in der Zukunft, ohne dass
    /// irgendwo ein Fehler auftauchte (Befund D-5).
    [Test]
    public async Task Der_Zeitstempel_entsteht_in_UTC_auch_bei_deutscher_Sitzungszeitzone()
    {
        await db.Database.ExecuteSqlRawAsync("SET TIME ZONE 'Europe/Berlin'");

        var vorher = DateTime.UtcNow;
        var kunde = new Fortissimo.Data.Entitaeten.Kunde { Name = "Zeitzonenkunde" };
        db.Kunden.Add(kunde);
        await db.SaveChangesAsync();

        var geschrieben = await db.Kunden.AsNoTracking()
            .Where(k => k.Id == kunde.Id).Select(k => k.CreatedAt).SingleAsync();

        // Grosszuegige Spanne: Es geht nicht um Sekunden, sondern darum, dass hier keine
        // ZWEI STUNDEN Versatz stehen.
        Assert.That(geschrieben, Is.EqualTo(vorher).Within(TimeSpan.FromMinutes(5)),
            "Der Wert stammt offenbar aus der Ortszeit, nicht aus UTC.");
    }

    /// Die Vereinsdaten sind ein Singleton - ab der zweiten Zeile faellt `SingleAsync` im
    /// Dienst mit einer 500 um. Bis v3.1.36 verhinderte nichts eine zweite; jetzt weist die
    /// Datenbank sie ab (Befund D-10).
    [Test]
    public void Eine_zweite_Vereinsdaten_Zeile_weist_die_Datenbank_ab()
    {
        var fehler = Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            db.Vereinsdaten.Add(new Fortissimo.Data.Entitaeten.Vereinsdaten { Id = 2, Name = "Zweiter Verein" });
            await db.SaveChangesAsync();
        });

        Assert.That(fehler!.InnerException, Is.TypeOf<PostgresException>()
            .And.Property(nameof(PostgresException.ConstraintName)).EqualTo("Vereinsdaten_nur_eine_zeile"));
    }
}
