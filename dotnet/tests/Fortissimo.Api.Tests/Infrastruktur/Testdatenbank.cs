using Fortissimo.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Fortissimo.Api.Tests;

namespace Fortissimo.Api.Tests.Infrastruktur;

/// Eine Datenbank je Testklasse statt je Testmethode.
///
/// `Anlegen` gehoert in `[OneTimeSetUp]` (Datenbank anlegen, Migrationen einspielen),
/// `Zuruecksetzen` in `[SetUp]` (leeren, ggf. neu saen, frischen Kontext liefern).
///
/// `TRUNCATE ... RESTART IDENTITY` setzt auch die Sequenzen zurueck: Ein Test sieht
/// dieselben Ids wie auf einer frisch angelegten Datenbank. Die Isolation bleibt damit
/// die von vorher, nur ohne die 268 Migrationsdurchgaenge je Lauf.
///
/// `mitSeed` haelt die Fixture jeder Klasse genau so, wie sie war: Zwanzig der
/// vierundzwanzig Klassen riefen bisher `Seed.Ausfuehren` in ihrem `[SetUp]`, vier nicht
/// (Kunden, Probenreihen, Terminarten, Vereinsdaten). Bedingungsloses Saeen haette diese
/// vier umgeworfen - der Seed legt unter anderem sieben Terminarten an, darunter
/// "Hochzeit", die `TerminartenServiceTests` selbst anlegt.
///
/// Der ServiceProvider - und mit ihm der Npgsql-Pool - entsteht **einmal je Instanz**.
/// Einer je Testmethode haette die Zahl offener Verbindungen genau dort wieder
/// hochgetrieben, wo dieser Umbau sie senkt (siehe PostgresContainer).
public sealed class Testdatenbank : IDisposable
{
    public string Verbindung { get; }
    private readonly ServiceProvider anbieter;
    private readonly string leerBefehl;
    private readonly bool mitSeed;
    private IServiceScope? bereich;

    private Testdatenbank(string verbindung, ServiceProvider anbieter, string leerBefehl, bool mitSeed)
    {
        Verbindung = verbindung;
        this.anbieter = anbieter;
        this.leerBefehl = leerBefehl;
        this.mitSeed = mitSeed;
    }

    public static async Task<Testdatenbank> Anlegen(string praefix, bool mitSeed = true)
    {
        var verbindung = await Datenbanken.NeuLeer(praefix);
        var anbieter = new ServiceCollection().AddFortissimoDbContext(verbindung)
            .MitEntschaerfterEfWarnung().BuildServiceProvider();
        using (var start = anbieter.CreateScope())
            await start.ServiceProvider.GetRequiredService<FortissimoDbContext>().Database.MigrateAsync();
        return new Testdatenbank(verbindung, anbieter, await LeerBefehl(verbindung), mitSeed);
    }

    /// Leert alle Tabellen, saet die Stammdaten neu (sofern angefordert) und liefert einen
    /// frischen Kontext - derselbe Zustand wie unmittelbar nach dem bisherigen `[SetUp]`
    /// auf einer neuen Datenbank. Der Kontext des vorigen Tests wird dabei entsorgt; ein
    /// Test darf ihn nicht ueber seine Methode hinaus festhalten.
    public async Task<FortissimoDbContext> Zuruecksetzen()
    {
        bereich?.Dispose();
        await using (var conn = new NpgsqlConnection(Verbindung))
        {
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand(leerBefehl, conn);
            await cmd.ExecuteNonQueryAsync();
        }
        bereich = anbieter.CreateScope();
        var db = bereich.ServiceProvider.GetRequiredService<FortissimoDbContext>();
        if (mitSeed) await Seed.Ausfuehren(db, "admin@test.local", "change-me-please", CancellationToken.None);
        return db;
    }

    public void Dispose()
    {
        bereich?.Dispose();
        anbieter.Dispose();
    }

    /// Alle Tabellen ausser der Migrationshistorie - die beschreibt das Schema, nicht die
    /// Daten. Einmal ermittelt und dann wiederverwendet: Der Tabellenbestand aendert sich
    /// waehrend eines Testlaufs nicht.
    private static async Task<string> LeerBefehl(string verbindung)
    {
        await using var conn = new NpgsqlConnection(verbindung);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            """
            SELECT string_agg(format('%I', tablename), ', ')
            FROM pg_tables
            WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'
            """, conn);
        return await cmd.ExecuteScalarAsync() is string tabellen && tabellen.Length > 0
            ? $"TRUNCATE TABLE {tabellen} RESTART IDENTITY CASCADE"
            : throw new InvalidOperationException("Keine Tabellen gefunden - liefen die Migrationen?");
    }
}
