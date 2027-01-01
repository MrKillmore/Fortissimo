using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Fortissimo.Api.Tests.Infrastruktur;

namespace Fortissimo.Api.Tests.Data;

/// Deckt die "Sentinel-Falle" von EF Core ab: Properties mit `HasDefaultValue(x)`,
/// bei denen `x` nicht der CLR-Standardwert des Typs ist (z.B. `true` bei `bool`),
/// wuerden ohne `HasSentinel` ein explizit gesetztes `false` als "nicht gesetzt"
/// missverstehen und stattdessen den DB-Default (`true`) schreiben.
public class DefaultsTests
{
    private ServiceProvider provider = null!;

    [OneTimeSetUp]
    public async Task Setup()
    {
        var verbindung = await Datenbanken.NeuMitPrismaMigrationen("defaults");
        provider = new ServiceCollection().AddFortissimoDbContext(verbindung).MitEntschaerfterEfWarnung().BuildServiceProvider();

        // ANSCHLIESSEND migrieren - genau wie beim echten Start und aus demselben Grund wie
        // in `LesetestTests`: Der blanke Prisma-Stand kennt keine Spalte, die nach der
        // Umstellung dazugekommen ist. Hier fiel das am 2026-09-20 mit
        // `Vereinsdaten.druckfusszeile` auf; der Test legt eine `Vereinsdaten`-Zeile an, und
        // EF schreibt dabei ALLE Spalten des heutigen Modells. Ohne diesen Schritt bricht
        // er bei jeder kuenftigen Spalte an einer der beiden hier benutzten Entitaeten -
        // aus einem Grund, der mit dem Sentinel-Verhalten, um das es hier geht, nichts zu
        // tun hat.
        using var start = provider.CreateScope();
        await DatenbankStart.Vorbereiten(start.ServiceProvider.GetRequiredService<FortissimoDbContext>(), CancellationToken.None);
    }

    [OneTimeTearDown] public void Teardown() => provider.Dispose();

    [Test]
    public async Task Explizites_Aktiv_false_bleibt_false_und_unbeachtetes_wird_true()
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FortissimoDbContext>();

        var kategorie = new StammdatenKategorie { Key = "test-defaults", Label = "Test" };
        db.StammdatenKategorien.Add(kategorie);
        await db.SaveChangesAsync();

        db.StammdatenWerte.Add(new StammdatenWert { KategorieId = kategorie.Id, Wert = "inaktiv", Aktiv = false });
        db.StammdatenWerte.Add(new StammdatenWert { KategorieId = kategorie.Id, Wert = "unbeachtet" });
        db.Users.Add(new User { Email = "inaktiv@b.de", PasswordHash = "x", Role = Role.MITGLIED, Aktiv = false });
        db.Users.Add(new User { Email = "unbeachtet@b.de", PasswordHash = "x", Role = Role.MITGLIED });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var inaktiverWert = await db.StammdatenWerte.SingleAsync(w => w.Wert == "inaktiv");
        Assert.That(inaktiverWert.Aktiv, Is.False, "explizit gesetztes Aktiv=false darf nicht zu true werden");

        var unbeachteterWert = await db.StammdatenWerte.SingleAsync(w => w.Wert == "unbeachtet");
        Assert.That(unbeachteterWert.Aktiv, Is.True, "unangetastetes Aktiv muss den DB-Default true bekommen");

        var inaktiverUser = await db.Users.SingleAsync(u => u.Email == "inaktiv@b.de");
        Assert.That(inaktiverUser.Aktiv, Is.False, "explizit gesetztes Aktiv=false darf nicht zu true werden");

        var unbeachteterUser = await db.Users.SingleAsync(u => u.Email == "unbeachtet@b.de");
        Assert.That(unbeachteterUser.Aktiv, Is.True, "unangetastetes Aktiv muss den DB-Default true bekommen");
    }

    // Fuer `int`-Properties (anders als bei `bool`) leitet EF Core den Sentinel-Wert
    // NICHT automatisch aus HasDefaultValue ab - hier war die Falle real: ohne
    // HasSentinel(7) waere ein explizites UmsatzsteuerProzent=0 (Kleinunternehmer)
    // still zu 7 geworden.
    [Test]
    public async Task Explizites_UmsatzsteuerProzent_0_bleibt_0_und_unbeachtetes_wird_7()
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FortissimoDbContext>();

        // Vollqualifiziert: seit Plan 2/Stapel 3 gibt es auch den Namensraum
        // Fortissimo.Api.Vereinsdaten (Controller/Service), der als CS0118 kollidieren
        // wuerde, wenn hier nur der bare Typname aus Fortissimo.Data.Entitaeten stuende.
        db.Vereinsdaten.Add(new Fortissimo.Data.Entitaeten.Vereinsdaten { Id = 1, Name = "Verein", UmsatzsteuerProzent = 0 });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var v = await db.Vereinsdaten.SingleAsync(x => x.Id == 1);
        Assert.That(v.UmsatzsteuerProzent, Is.EqualTo(0), "explizit gesetztes UmsatzsteuerProzent=0 darf nicht zu 7 werden");
    }
}
