using Fortissimo.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Fortissimo.Demodaten;

/// Setzt das Demosystem auf seinen Ausgangszustand zurück.
///
/// **Warum das sein muss:** Die Demo steht öffentlich, und ihre Zugangsdaten stehen in der
/// Broschüre. Wer sich anmeldet, kann alles tun, was ein Administrator kann — Mitglieder
/// löschen, Unsinn eintragen, das Passwort ändern und damit den nächsten Besucher
/// aussperren. Der Nutzer am 2026-09-18: "so werden Teständerungen etc. dauerhaft
/// unmöglich und überschrieben". Nach jedem Lauf steht wieder derselbe Verein da.
///
/// **`TRUNCATE`, nicht `DROP SCHEMA`.** Die Migrationshistorie
/// (`__EFMigrationsHistory`) bleibt damit stehen, und der nächste Start spielt nicht alle
/// Migrationen erneut ein. `RESTART IDENTITY` setzt die Sequenzen mit zurück: Die
/// Mitglieder tragen danach wieder dieselben Ids, und ein Link auf einen Termin aus einer
/// Vorführung führt weiterhin zu demselben Termin.
///
/// **Dateien im Objektspeicher räumt dies NICHT auf.** Wer in der Demo etwas hochlädt,
/// hinterlässt die Datei in der Ablage; ihre Verknüpfung ist nach dem Zurücksetzen weg, die
/// Datei liegt weiter dort. Das kostet Platz, aber niemanden Daten - und ein Werkzeug, das
/// dafür Zugriff auf das Volume bräuchte, wäre ein zweiter Weg in die Ablage. Wenn es eines
/// Tages stört: den Bucket beim Zurücksetzen leeren, an einer Stelle, mit demselben
/// Speicher-Dienst, den die Anwendung benutzt.
public static class Ruecksetzung
{
    /// Leert jede Tabelle außer der Migrationshistorie und baut den Demobestand neu auf.
    public static async Task Fuehre(FortissimoDbContext db, string verbindung, string adminEmail,
        string adminPasswort, CancellationToken abbruch)
    {
        var befehl = await LeerBefehl(verbindung, abbruch);
        await db.Database.ExecuteSqlRawAsync(befehl, abbruch);

        // Nach `TRUNCATE` ist der ChangeTracker veraltet - die Zeilen sind weg, er hält sie
        // weiter. Dieselbe Falle wie bei der Erstbefüllung aus dem Altsystem.
        db.ChangeTracker.Clear();

        await Seed.Ausfuehren(db, adminEmail, adminPasswort, abbruch);
        await new Demobestand(db).Erzeuge(abbruch);
    }

    /// Alle Tabellen des Schemas in einem Befehl - **ohne** `__EFMigrationsHistory`, sonst
    /// hielte die Datenbank sich für unmigriert. Die Liste wird gelesen, nicht gepflegt:
    /// Eine neue Tabelle ist damit von selbst dabei.
    private static async Task<string> LeerBefehl(string verbindung, CancellationToken abbruch)
    {
        await using var conn = new NpgsqlConnection(verbindung);
        await conn.OpenAsync(abbruch);
        await using var cmd = new NpgsqlCommand(
            """
            SELECT string_agg(format('%I', tablename), ', ')
            FROM pg_tables
            WHERE schemaname = 'public'
              AND tablename NOT IN ('__EFMigrationsHistory', '_prisma_migrations')
            """, conn);

        return await cmd.ExecuteScalarAsync(abbruch) is string tabellen && tabellen.Length > 0
            ? $"TRUNCATE TABLE {tabellen} RESTART IDENTITY CASCADE"
            : throw new InvalidOperationException(
                "Keine Tabellen gefunden - lief die Anwendung schon einmal gegen diese Datenbank?");
    }
}
