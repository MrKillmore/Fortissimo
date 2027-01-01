using Fortissimo.Data;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Fortissimo.Api.Tests.Infrastruktur;

namespace Fortissimo.Api.Tests.Data;

public class SeedTests
{
    /// In eine Datenbank, in der schon Mitglieder stehen, kommen **keine Beispielwerte**
    /// mehr - der Nutzer am 2026-09-18 zur Erstbefuellung aus dem Altsystem: "und bitte
    /// dann auch keine Seed-Daten".
    ///
    /// Vorher lief der Seed bei jedem Start durch und ergaenzte, was fehlte. Nach einer
    /// Erstbefuellung waeren neben den siebzehn uebernommenen Terminarten wieder
    /// "Hochzeit", "Firmenfeier" und fuenf weitere aufgetaucht - und zwar jedes Mal neu,
    /// auch wenn man sie loescht.
    ///
    /// Die **Kategorien** kommen trotzdem: Ihre Keys stehen fest im Code, und ohne sie
    /// laesst die Uebernahme jede Zuordnung lautlos aus.
    [Test]
    public async Task In_einer_belegten_Datenbank_legt_er_nur_noch_die_Kategorien_an()
    {
        var db = new ServiceCollection().AddFortissimoDbContext(await Datenbanken.NeuLeer("seed-belegt")).MitEntschaerfterEfWarnung().BuildServiceProvider().GetRequiredService<FortissimoDbContext>();
        await db.Database.MigrateAsync();

        // Ein Mitglied macht die Datenbank "belegt". Es braucht einen Mitgliedsstatus,
        // also erst die Kategorien anlegen - genau das tut der Seed auch dann noch.
        await Seed.Ausfuehren(db, "admin@test.local", "change-me-please", CancellationToken.None);
        var status = await db.StammdatenWerte.Include(w => w.Kategorie)
            .FirstAsync(w => w.Kategorie.Key == "mitgliedsstatus");
        db.Mitglieder.Add(new Fortissimo.Data.Entitaeten.Mitglied { Vorname = "Vorhandenes", Nachname = "Mitglied", MitgliedsstatusId = status.Id });
        await db.SaveChangesAsync();

        // Alles ausser den Kategorien wegraeumen - so sieht es nach einer Erstbefuellung aus.
        await db.Terminarten.ExecuteDeleteAsync();
        await db.Probenreihen.ExecuteDeleteAsync();
        var anreden = await db.StammdatenWerte.Where(w => w.Kategorie.Key == "anreden").ExecuteDeleteAsync();
        Assert.That(anreden, Is.GreaterThan(0), "der Testaufbau muss etwas zu löschen gehabt haben");

        await Seed.Ausfuehren(db, "admin@test.local", "change-me-please", CancellationToken.None);

        Assert.Multiple(async () =>
        {
            Assert.That(await db.Terminarten.CountAsync(), Is.EqualTo(0), "keine Beispiel-Terminarten mehr");
            Assert.That(await db.Probenreihen.CountAsync(), Is.EqualTo(0));
            Assert.That(await db.StammdatenWerte.CountAsync(w => w.Kategorie.Key == "anreden"), Is.EqualTo(0));
            Assert.That(await db.StammdatenKategorien.CountAsync(), Is.EqualTo(11), "die Kategorien bleiben - ihre Keys stehen im Code");
        });
    }

    /// <summary>The categories the code files its own documents under are restored in a used database.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    [Test]
    public async Task Die_vom_Code_benoetigten_Dateikategorien_sind_immer_da()
    {
        var db = new ServiceCollection().AddFortissimoDbContext(await Datenbanken.NeuLeer("seed-dateikategorien")).MitEntschaerfterEfWarnung().BuildServiceProvider().GetRequiredService<FortissimoDbContext>();
        await db.Database.MigrateAsync();
        await Seed.Ausfuehren(db, "admin@test.local", "change-me-please", CancellationToken.None);
        var status = await db.StammdatenWerte.FirstAsync(w => w.Kategorie.Key == "mitgliedsstatus");
        db.Mitglieder.Add(new Fortissimo.Data.Entitaeten.Mitglied { Vorname = "Vorhandenes", Nachname = "Mitglied", MitgliedsstatusId = status.Id });
        await db.SaveChangesAsync();
        await db.StammdatenWerte.Where(w => w.Kategorie.Key == "dateikategorien").ExecuteDeleteAsync();
        db.ChangeTracker.Clear(); // wie ein neuer Start: nichts Geloeschtes mehr im Kontext

        await Seed.Ausfuehren(db, "admin@test.local", "change-me-please", CancellationToken.None);
        await Seed.Ausfuehren(db, "admin@test.local", "change-me-please", CancellationToken.None);

        var werte = await db.StammdatenWerte.Where(w => w.Kategorie.Key == "dateikategorien").Select(w => w.Wert).ToListAsync();
        Assert.That(werte, Is.EquivalentTo(new[] { "Dokument", "Rechnung" }));
    }

    [Test]
    public async Task Legt_Admin_und_Stammdaten_idempotent_an()
    {
        var db = new ServiceCollection().AddFortissimoDbContext(await Datenbanken.NeuLeer("seed")).MitEntschaerfterEfWarnung().BuildServiceProvider().GetRequiredService<FortissimoDbContext>();
        await db.Database.MigrateAsync();

        Assert.That(await Seed.Ausfuehren(db, "admin@test.local", "change-me-please", CancellationToken.None), Is.True);
        Assert.That(await Seed.Ausfuehren(db, "admin@test.local", "change-me-please", CancellationToken.None), Is.False);

        var admin = await db.Users.SingleAsync();
        Assert.That(admin.Role, Is.EqualTo(Role.ADMINISTRATOR));
        Assert.That(BCrypt.Net.BCrypt.Verify("change-me-please", admin.PasswordHash), Is.True);
        Assert.That(admin.PasswordHash, Does.StartWith("$2"));

        // Zehn Kategorien aus seed.ts (anreden, geschlecht, mitgliedsstatus,
        // register-stimmlagen, jackengroessen, hosengroessen, dateikategorien,
        // vortragsarten, notengattungen, ausruestungstypen) plus "aemter", die am
        // 2026-09-15 dazukam - macht elf.
        Assert.That(await db.StammdatenKategorien.CountAsync(), Is.EqualTo(11));
        Assert.That(await db.StammdatenWerte.CountAsync(k => k.Kategorie.Key == "jackengroessen"), Is.EqualTo(31));
        Assert.That(await db.Probenreihen.CountAsync(), Is.EqualTo(2));
        Assert.That(await db.Terminarten.CountAsync(), Is.EqualTo(7));
        Assert.That((await db.Terminarten.SingleAsync(t => t.Wert == "Hochzeit")).PreisvorschlagCent, Is.EqualTo(60000));

        // Idempotenz zusaetzlich ueber die Stammdaten pruefen, nicht nur ueber den Admin:
        // ein zweiter Lauf darf keine Duplikate anlegen.
        Assert.That(await db.StammdatenKategorien.CountAsync(), Is.EqualTo(11));
        Assert.That(await db.StammdatenWerte.CountAsync(), Is.EqualTo(31 + 31 + 4 + 4 + 5 + 4 + 4 + 2 + 3 + 6 + 10));
        Assert.That(await db.Probenreihen.CountAsync(), Is.EqualTo(2));
        Assert.That(await db.Terminarten.CountAsync(), Is.EqualTo(7));
    }
}
