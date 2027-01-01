using Fortissimo.Data;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Fortissimo.Api.Tests.Infrastruktur;

namespace Fortissimo.Api.Tests.Data;

public class LesetestTests
{
    private ServiceProvider provider = null!;

    [OneTimeSetUp]
    public async Task Setup()
    {
        var verbindung = await Datenbanken.NeuMitPrismaMigrationen("lesetest");
        provider = new ServiceCollection().AddFortissimoDbContext(verbindung).MitEntschaerfterEfWarnung().BuildServiceProvider();

        // Die Bestandsdatenbank wird ANSCHLIESSEND migriert - genau wie beim echten Start
        // (DatenbankStart: Baseline eintragen, dann die Folgemigrationen ausfuehren).
        //
        // Vorher lief der Test gegen den blanken Prisma-Stand und brauchte eine wachsende
        // Ausnahmeliste: jede nach Prisma angelegte Tabelle UND jede nach Prisma
        // hinzugefuegte Spalte brach ihn (zuletzt Ausruestungsgegenstand.altId, v3.1.6).
        // Eine Ausnahme nimmt aber die ganze Entitaet aus der Pruefung - der Test wurde mit
        // jeder Aenderung schwaecher. So deckt er stattdessen ALLE Entitaeten ab und prueft
        // die fachlich nuetzlichere Aussage: Laesst sich das heutige EF-Modell gegen eine
        // echte, aus Prisma hervorgegangene Datenbank lesen?
        using var start = provider.CreateScope();
        await DatenbankStart.Vorbereiten(start.ServiceProvider.GetRequiredService<FortissimoDbContext>(), CancellationToken.None);
    }

    [OneTimeTearDown] public void Teardown() => provider.Dispose();

    [Test]
    public async Task Jede_Entitaet_laesst_sich_gegen_das_Prisma_Schema_abfragen()
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FortissimoDbContext>();
        // InstrumententypVortragsart ist eine reine Verknuepfungstabelle ohne eigene
        // Spalten - EF bildet sie als "shared-type"-Entitaet (Dictionary<string, object>)
        // fuer die Many-to-Many-Navigation ab statt als eigene Klasse. Set<T>() kennt
        // solche Entitaeten nicht; sie werden ueber die Navigation mitgetestet.
        //
        // Seit die Datenbank im Setup vollstaendig migriert wird, braucht es KEINE
        // Ausnahmeliste mehr: Jede Entitaet des Modells wird geprueft, auch die nach Prisma
        // entstandenen (MitgliedAmt, MitgliedProbenreihe, DateianhangVerknuepfung).
        foreach (var typ in db.Model.GetEntityTypes().Where(t => !t.HasSharedClrType))
        {
            var methode = typeof(LesetestTests).GetMethod(nameof(Lade), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.MakeGenericMethod(typ.ClrType);
            await (Task)methode.Invoke(null, [db])!;
        }
    }

    private static async Task Lade<T>(FortissimoDbContext db) where T : class => await db.Set<T>().AsNoTracking().Take(1).ToListAsync();

    [Test]
    public async Task Schreibt_und_liest_einen_User_mit_Enum_und_UTC_Zeitstempel()
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FortissimoDbContext>();

        // Ein default(DateTime) traefe den HasDefaultValueSql("CURRENT_TIMESTAMP")-Sentinel
        // und EF wuerde die Spalte gar nicht erst schreiben - der Schreibpfad der
        // ZeitstempelKonvention (Konverter.v =>) bliebe unausgefuehrt. Deshalb hier explizit
        // gesetzte Werte, einmal Utc (bleibt unveraendert, nur Kind -> Unspecified) und
        // einmal Local (muss vorher nach Utc konvertiert werden).
        var erstelltUtc = new DateTime(2026, 9, 9, 10, 30, 0, DateTimeKind.Utc);
        db.Users.Add(new Fortissimo.Data.Entitaeten.User { Email = "a@b.de", PasswordHash = "x", Role = Role.VERWALTUNG, CreatedAt = erstelltUtc });

        var erstelltLokal = new DateTime(2026, 9, 9, 12, 30, 0, DateTimeKind.Local);
        db.Users.Add(new Fortissimo.Data.Entitaeten.User { Email = "c@d.de", PasswordHash = "x", Role = Role.MITGLIED, CreatedAt = erstelltLokal });

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var u = await db.Users.SingleAsync(x => x.Email == "a@b.de");
        Assert.That(u.Role, Is.EqualTo(Role.VERWALTUNG));
        Assert.That(u.CreatedAt.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(u.CreatedAt, Is.EqualTo(erstelltUtc));

        var uLokal = await db.Users.SingleAsync(x => x.Email == "c@d.de");
        Assert.That(uLokal.CreatedAt.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(uLokal.CreatedAt, Is.EqualTo(erstelltLokal.ToUniversalTime()));
    }
}
