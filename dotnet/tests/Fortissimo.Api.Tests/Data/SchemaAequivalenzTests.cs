using Npgsql;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Api.Tests.Data;

public class SchemaAequivalenzTests
{
    private const string Spalten = """
        SELECT table_name || '.' || column_name || ' ' || data_type || ' ' || udt_name || ' null=' || is_nullable || ' default=' || coalesce(column_default, '-') || ' prec=' || coalesce(datetime_precision::text, character_maximum_length::text, numeric_precision::text || ',' || numeric_scale::text, '-')
        FROM information_schema.columns WHERE table_schema = 'public' AND table_name NOT IN ('_prisma_migrations', '__EFMigrationsHistory')
        ORDER BY 1
        """;
    private const string Constraints = """
        SELECT conrelid::regclass::text || ' ' || conname || ' ' || replace(pg_get_constraintdef(oid), ' ON UPDATE CASCADE', '')
        FROM pg_constraint WHERE connamespace = 'public'::regnamespace AND conrelid::regclass::text NOT IN ('_prisma_migrations', '"__EFMigrationsHistory"')
        ORDER BY 1
        """;
    private const string Indizes = """
        SELECT indexdef FROM pg_indexes WHERE schemaname = 'public' AND tablename NOT IN ('_prisma_migrations', '__EFMigrationsHistory') ORDER BY 1
        """;
    private const string Enums = """
        SELECT t.typname || ':' || string_agg(e.enumlabel, ',' ORDER BY e.enumsortorder)
        FROM pg_type t JOIN pg_enum e ON e.enumtypid = t.oid GROUP BY t.typname ORDER BY 1
        """;

    [Test]
    public async Task EF_Initialmigration_erzeugt_dasselbe_Schema_wie_Prisma()
    {
        var prisma = await Datenbanken.NeuMitPrismaMigrationen("prisma");
        var ef = await Datenbanken.NeuLeer("ef");
        var db = new ServiceCollection().AddFortissimoDbContext(ef).MitEntschaerfterEfWarnung().BuildServiceProvider().GetRequiredService<FortissimoDbContext>();
        // Bewusst nur bis zur Initialmigration, nicht MigrateAsync() (= bis HEAD): dieser
        // Test belegt, dass die Initialmigration das Prisma-Schema reproduziert - eine
        // Konvertierungsaussage, keine laufende Invariante. Mit MigrateAsync() wuerde jede
        // weitere EF-Migration (die das Schema absichtlich weiterentwickelt) den Test rot
        // machen, ohne dass ein "richtiges" Nachziehen existiert.
        await db.Database.GetService<IMigrator>().MigrateAsync(db.Database.GetMigrations().First());

        foreach (var (name, sql) in new[] { ("Enums", Enums), ("Spalten", Spalten), ("Constraints", Constraints), ("Indizes", Indizes) })
        {
            var a = await Zeilen(prisma, sql);
            var b = await Zeilen(ef, sql);
            Assert.That(b, Is.EqualTo(a), $"{name} weichen ab");
        }
    }

    private static async Task<List<string>> Zeilen(string verbindung, string sql)
    {
        await using var conn = new NpgsqlConnection(verbindung);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var r = await cmd.ExecuteReaderAsync();
        var liste = new List<string>();
        while (await r.ReadAsync()) liste.Add(r.GetString(0));
        return liste;
    }
}
