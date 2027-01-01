using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Fortissimo.Data;

/// Bringt die Datenbank auf den Stand des Modells.
///
/// Eine Bestandsdatenbank (von Prisma migriert) erkennt man an `_prisma_migrations`
/// ohne `__EFMigrationsHistory`: dort wird die Initialmigration nur als angewendet
/// eingetragen, nicht ausgefuehrt - das Schema existiert ja schon. Alles Spaetere
/// laeuft ueber EF-Migrationen.
///
/// `IHistoryRepository.ExistsAsync` wird hier bewusst NICHT zur Erkennung
/// verwendet: es liefert in dieser Kombination aus EF Core 10.0.12 und
/// Npgsql.EntityFrameworkCore.PostgreSQL 10.0.3 auch auf einer komplett leeren,
/// frisch angelegten Datenbank `true` (siehe task-3-report.md). Der direkte
/// `to_regclass`-Tabellencheck ist zuverlaessig und wird deshalb fuer beide
/// Tabellen (`_prisma_migrations` und `__EFMigrationsHistory`) verwendet.
public static class DatenbankStart
{
    public static async Task<string> Vorbereiten(FortissimoDbContext db, CancellationToken ct)
    {
        var historie = db.GetService<IHistoryRepository>();
        var hatPrisma = await ExistiertTabelle(db, "_prisma_migrations", ct);
        var hatEf = await ExistiertTabelle(db, "__EFMigrationsHistory", ct);

        if (hatPrisma && !hatEf)
        {
            var initial = db.Database.GetMigrations().First();
            // Beide Skripte muessen als eine Einheit gelten: ein Absturz zwischen
            // CreateScript und InsertScript liesse sonst eine leere __EFMigrationsHistory
            // zurueck, wonach jeder weitere Start mit "type ... already exists" scheitert,
            // weil die Initialmigration erneut real ausgefuehrt wuerde.
            await using (var transaktion = await db.Database.BeginTransactionAsync(ct))
            {
                await db.Database.ExecuteSqlRawAsync(historie.GetCreateScript(), ct);
                await db.Database.ExecuteSqlRawAsync(historie.GetInsertScript(new HistoryRow(initial, ProductInfo.GetVersion())), ct);
                await transaktion.CommitAsync(ct);
            }
            await db.Database.MigrateAsync(ct);
            return "baseline";
        }

        var offen = (await db.Database.GetPendingMigrationsAsync(ct)).Any();
        await db.Database.MigrateAsync(ct);
        return offen ? "migriert" : "aktuell";
    }

    private static async Task<bool> ExistiertTabelle(DbContext db, string name, CancellationToken ct)
    {
        var conn = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT to_regclass('public.\"{name}\"') IS NOT NULL";
        return (bool)(await cmd.ExecuteScalarAsync(ct))!;
    }
}
