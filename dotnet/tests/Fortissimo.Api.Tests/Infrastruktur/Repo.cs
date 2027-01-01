namespace Fortissimo.Api.Tests.Infrastruktur;

public static class Repo
{
    /// Projektwurzel = das Verzeichnis, das dotnet/tests/Referenz/prisma/migrations enthaelt.
    /// Der Anker ist bewusst die historische Prisma-Referenz (siehe deren README): Sie liegt
    /// im Repository, nicht im Testausgabeverzeichnis, und wird nie umbenannt.
    public static string Wurzel()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "dotnet", "tests", "Referenz", "prisma", "migrations")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Projektwurzel nicht gefunden");
    }

    /// Das Prisma-Schema und seine Migrationen als historische Referenz - Grundlage des
    /// Konvertierungsnachweises (SchemaAequivalenzTests) und des Baseline-Pfads in DatenbankStart.
    public static string PrismaReferenz(params string[] pfad) =>
        Path.Combine(new[] { Wurzel(), "dotnet", "tests", "Referenz", "prisma" }.Concat(pfad).ToArray());
}
