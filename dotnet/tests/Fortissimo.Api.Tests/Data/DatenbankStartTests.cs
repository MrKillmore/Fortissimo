using Fortissimo.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Fortissimo.Api.Tests.Infrastruktur;

namespace Fortissimo.Api.Tests.Data;

public class DatenbankStartTests
{
    private static FortissimoDbContext Kontext(string verbindung) =>
        new ServiceCollection().AddFortissimoDbContext(verbindung).MitEntschaerfterEfWarnung().BuildServiceProvider().GetRequiredService<FortissimoDbContext>();

    [Test]
    public async Task Bestandsdatenbank_bekommt_nur_die_Baseline_und_keine_zweite_Tabelle()
    {
        var db = Kontext(await Datenbanken.NeuMitPrismaMigrationen("baseline"));
        var ergebnis = await DatenbankStart.Vorbereiten(db, CancellationToken.None);
        Assert.That(ergebnis, Is.EqualTo("baseline"));
        Assert.That(await db.Database.GetPendingMigrationsAsync(), Is.Empty);

        // Die Initial-Migration wird nur EINGETRAGEN - die Tabellen stehen ja schon, Prisma
        // hat sie gebaut. Jede SPAETERE Migration laeuft dagegen wirklich; ohne sie fehlten
        // der Bestandsdatenbank die neuen Tabellen und Regeln. Genau das ist der Sinn der
        // Baseline, und genau das prueft die Abfrage darunter.
        //
        // Gegen die LISTE der bekannten Migrationen, nicht gegen eine feste Anzahl: Die Zahl
        // stand hier fest verdrahtet und musste mit jeder neuen Migration nachgezogen werden,
        // obwohl die Aussage des Tests nie von ihr abhing. Der Vergleich mit
        // `GetMigrations()` prueft mehr, nicht weniger - er faellt auch auf, wenn eine
        // Migration in der falschen REIHENFOLGE eingetragen wird oder eine mittendrin fehlt.
        var angewandt = (await db.Database.GetAppliedMigrationsAsync()).ToList();
        Assert.That(angewandt, Is.EqualTo(db.Database.GetMigrations().ToList()).AsCollection);
        Assert.That(angewandt.First(), Does.EndWith("_Initial"));
        Assert.That(await db.MitgliedAemter.CountAsync(), Is.Zero, "die Folgemigration muss wirklich gelaufen sein");

        // Ein zweiter Start ist ein No-op.
        Assert.That(await DatenbankStart.Vorbereiten(db, CancellationToken.None), Is.EqualTo("aktuell"));
    }

    [Test]
    public async Task Leere_Datenbank_wird_von_EF_migriert()
    {
        var db = Kontext(await Datenbanken.NeuLeer("frisch"));
        Assert.That(await DatenbankStart.Vorbereiten(db, CancellationToken.None), Is.EqualTo("migriert"));
        Assert.That(await db.Users.CountAsync(), Is.Zero);
    }
}
