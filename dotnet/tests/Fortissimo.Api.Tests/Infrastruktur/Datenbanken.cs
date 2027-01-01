using Npgsql;
using Fortissimo.Api.Tests;

namespace Fortissimo.Api.Tests.Infrastruktur;

public static class Datenbanken
{
    private static int zaehler;

    public static async Task<string> NeuLeer(string praefix)
    {
        var name = $"{praefix}_{Interlocked.Increment(ref zaehler)}_{Guid.NewGuid():N}".ToLowerInvariant();
        await using var conn = new NpgsqlConnection(PostgresContainer.Verbindung);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", conn);
        await cmd.ExecuteNonQueryAsync();
        // Jede Testfixture baut ihre eigene DI-Wurzel und damit ihren eigenen Npgsql-Pool
        // (siehe PostgresContainer.Start). Die Npgsql-Defaults (MaxPoolSize=100,
        // ConnectionIdleLifetime=300s - laenger als der ganze Testlauf) haetten sonst mit
        // jeder weiteren Fixture wieder eine Anhebung von max_connections erzwungen. Ein
        // enger Pool je Fixture reicht: Tests laufen sequenziell innerhalb einer Fixture,
        // ungenutzte Verbindungen werden nach 10s statt 300s wieder freigegeben (10s ist das
        // Minimum: Npgsql verlangt ConnectionIdleLifetime >= ConnectionPruningInterval,
        // dessen Default ebenfalls 10s betraegt).
        return new NpgsqlConnectionStringBuilder(PostgresContainer.Verbindung) { Database = name, MaxPoolSize = 5, ConnectionIdleLifetime = 10 }.ConnectionString;
    }

    /// Spielt die Prisma-Migrationen (SQL-Dateien) der Reihe nach ein - genau so sieht die Bestandsdatenbank aus.
    public static async Task<string> NeuMitPrismaMigrationen(string praefix)
    {
        var verbindung = await NeuLeer(praefix);
        var ordner = Repo.PrismaReferenz("migrations");
        await using var conn = new NpgsqlConnection(verbindung);
        await conn.OpenAsync();
        await using (var t = new NpgsqlCommand("CREATE TABLE \"_prisma_migrations\" (id text primary key, checksum text, finished_at timestamptz, migration_name text, logs text, rolled_back_at timestamptz, started_at timestamptz default now(), applied_steps_count int default 0)", conn))
            await t.ExecuteNonQueryAsync();
        foreach (var dir in Directory.GetDirectories(ordner).OrderBy(d => d, StringComparer.Ordinal))
        {
            var sql = await File.ReadAllTextAsync(Path.Combine(dir, "migration.sql"));
            await using var cmd = new NpgsqlCommand(sql, conn);
            await cmd.ExecuteNonQueryAsync();
            await using var ins = new NpgsqlCommand("INSERT INTO \"_prisma_migrations\"(id, migration_name, finished_at) VALUES (gen_random_uuid()::text, @n, now())", conn);
            ins.Parameters.AddWithValue("n", Path.GetFileName(dir));
            await ins.ExecuteNonQueryAsync();
        }
        return verbindung;
    }
}
