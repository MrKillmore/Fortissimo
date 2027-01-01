using Fortissimo.Api.Protokoll;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Fortissimo.Shared.Protokoll;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Fortissimo.Api.Tests.Infrastruktur;

namespace Fortissimo.Api.Tests.Protokoll;

public class ProtokollServiceTests
{
    // Jeder schreibende Test bekommt seine eigene Datenbank (wie SeedTests): die Tests
    // legen bewusst Eintraege mit ueberlappenden Stufen/Zeitpunkten an, ein gemeinsamer
    // Zustand ueber [OneTimeSetUp] wuerde die Tests von der Ausfuehrungsreihenfolge abhaengig machen.
    //
    // Ein gemeinsamer ServiceProvider statt eines einzelnen DbContext: `Schreibe` oeffnet
    // ueber `IServiceScopeFactory` einen eigenen Scope (siehe ProtokollService) - der muss
    // aus demselben Provider stammen wie `db`, damit beide dieselbe Datenbank treffen.
    private static async Task<(FortissimoDbContext Db, ProtokollService Service, ServiceProvider Sp)> NeueDb(string praefix)
    {
        var sp = new ServiceCollection().AddFortissimoDbContext(await Datenbanken.NeuLeer(praefix)).MitEntschaerfterEfWarnung().BuildServiceProvider();
        var db = sp.GetRequiredService<FortissimoDbContext>();
        await db.Database.MigrateAsync();
        return (db, new ProtokollService(db, sp.GetRequiredService<IServiceScopeFactory>(), NullLogger<ProtokollService>.Instance), sp);
    }

    [Test]
    public void Stichtage_liegen_90_und_365_Tage_zurueck()
    {
        var jetzt = new DateTime(2026, 9, 9, 3, 40, 0, DateTimeKind.Utc);
        var s = ProtokollService.Stichtage(jetzt);
        Assert.That(s[ProtokollStufe.INFO], Is.EqualTo(jetzt.AddDays(-90)));
        Assert.That(s[ProtokollStufe.WARNUNG], Is.EqualTo(jetzt.AddDays(-365)));
        Assert.That(s[ProtokollStufe.FEHLER], Is.EqualTo(jetzt.AddDays(-365)));
    }

    [Test]
    public async Task Schreibt_kuerzt_Details_und_sucht_unabhaengig_von_Gross_Kleinschreibung()
    {
        var (db, service, sp) = await NeueDb("protokoll-schreibt");
        await using var _ = db;
        await using var __ = sp;

        await service.Fehler(ProtokollBereich.SYSTEM, "Kaputt", new string('x', 5000), "admin@test.local");
        await service.Info(ProtokollBereich.ANMELDUNG, "Anmeldung: Max@Example.org", benutzer: "Max@Example.org");

        var alle = await service.Liste(new ProtokollFilterDto());
        Assert.That(alle[0].Text, Is.EqualTo("Anmeldung: Max@Example.org"), "neueste zuerst");
        Assert.That(alle.Single(e => e.Text == "Kaputt").Details, Has.Length.EqualTo(4000));

        var treffer = await service.Liste(new ProtokollFilterDto { Suche = "max@example" });
        Assert.That(treffer, Has.Count.EqualTo(1));
        Assert.That(await service.Liste(new ProtokollFilterDto { Stufe = ProtokollStufe.FEHLER }), Has.Count.EqualTo(1));
    }

    /// Zaehlt Fehler-Log-Aufrufe, ohne echtes Logging zu betreiben (gleiches Muster wie
    /// ZeitplanDienstTests.LogSpion/TokenDienstTests.LogSpion).
    private sealed class LogSpion : ILogger<ProtokollService>
    {
        public int FehlerAufrufe;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        { if (logLevel == LogLevel.Error) FehlerAufrufe++; }
    }

    /// `Schreibe` wirft nie: ein fehlgeschlagener Protokolleintrag darf den eigentlichen
    /// Vorgang nicht mitreissen. Der entsorgte ServiceProvider erzwingt einen echten
    /// Fehlschlag beim Oeffnen des eigenen Scopes (ObjectDisposedException), nicht nur eine
    /// Annahme - der Fehler-Log-Aufruf belegt, dass tatsaechlich etwas fehlgeschlagen ist
    /// und nicht nur zufaellig nichts geworfen wurde.
    [Test]
    public async Task Schreibe_wirft_nicht_wenn_das_Wegschreiben_fehlschlaegt()
    {
        var (db, _, sp) = await NeueDb("protokoll-schreibfehler");
        var log = new LogSpion();
        var service = new ProtokollService(db, sp.GetRequiredService<IServiceScopeFactory>(), log);
        sp.Dispose();

        Assert.DoesNotThrowAsync(() => service.Fehler(ProtokollBereich.SYSTEM, "kommt nie an"));
        Assert.That(log.FehlerAufrufe, Is.EqualTo(1), "ein echter Fehlschlag beim Schreiben muss geloggt werden, nicht nur verschluckt");
    }

    /// Kernaussage des Fixes (Review-Punkt 1): `Schreibe` schreibt ueber einen eigenen
    /// Scope/DbContext - ein Rollback der Transaktion, in der der Aufrufer steckt, darf den
    /// Protokolleintrag nicht mitreissen. Vor dem Fix haette der Eintrag im selben
    /// DbContext/derselben Transaktion gelegen und waere mit zurueckgerollt worden.
    [Test]
    public async Task Protokolleintrag_ueberlebt_ein_Rollback_der_aufrufenden_Transaktion()
    {
        var (db, service, sp) = await NeueDb("protokoll-transaktion");
        await using var _ = db;
        await using var __ = sp;

        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            db.Users.Add(new User { Email = "wird-verworfen@test.local", PasswordHash = "x", Role = Role.MITGLIED });
            await db.SaveChangesAsync();
            await service.Info(ProtokollBereich.SYSTEM, "innerhalb einer rollback-transaktion");
            await tx.RollbackAsync();
        }

        Assert.That(await db.Users.AnyAsync(u => u.Email == "wird-verworfen@test.local"), Is.False,
            "die aufrufende Transaktion selbst muss tatsaechlich zurueckgerollt worden sein");
        Assert.That(await db.Protokolleintraege.AnyAsync(e => e.Text == "innerhalb einer rollback-transaktion"), Is.True,
            "der Protokolleintrag darf den Rollback der Aufrufer-Transaktion nicht mitmachen");
    }

    [Test]
    public async Task Bereinigt_nach_Stufe_und_protokolliert_das_Ergebnis()
    {
        var (db, service, sp) = await NeueDb("protokoll-bereinigt");
        await using var _ = db;
        await using var __ = sp;

        var alt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        db.Protokolleintraege.AddRange(
            new() { Zeitpunkt = alt, Stufe = ProtokollStufe.INFO, Bereich = ProtokollBereich.SYSTEM, Text = "alt-info" },
            new() { Zeitpunkt = alt, Stufe = ProtokollStufe.FEHLER, Bereich = ProtokollBereich.SYSTEM, Text = "alt-fehler" });
        await db.SaveChangesAsync();

        var ergebnis = await service.Bereinige(new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc), "admin@test.local");
        Assert.That(ergebnis.Geloescht, Is.EqualTo(1), "nur INFO ist nach 151 Tagen faellig");
        Assert.That(await db.Protokolleintraege.AnyAsync(e => e.Text == "alt-fehler"), Is.True);
        Assert.That(await db.Protokolleintraege.AnyAsync(e => e.Text.StartsWith("Protokoll bereinigt: 1")), Is.True);
    }
}
