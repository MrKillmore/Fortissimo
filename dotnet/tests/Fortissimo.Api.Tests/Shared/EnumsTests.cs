using Fortissimo.Shared;

namespace Fortissimo.Api.Tests.Shared;

public class EnumsTests
{
    [Test]
    public void Rollen_entsprechen_den_Prisma_Labels()
    {
        Assert.That(Enum.GetNames<Role>(), Is.EqualTo(new[] { "ADMINISTRATOR", "VERWALTUNG", "MITGLIED", "ZUSCHAUER" }));
    }

    /// <summary>
    /// Werte, die nach der Umstellung von Prisma auf EF dazukamen und deshalb nicht im historischen Schema stehen.
    /// </summary>
    private static readonly Dictionary<string, string[]> SpaeterErgaenzt = new()
    {
        // 2026-11-01: manuell setzbarer Endzustand, siehe TerminAbschlussService.
        ["TerminStatus"] = ["ABGESCHLOSSEN"],
    };

    [Test]
    public void Alle_Enums_aus_schema_prisma_existieren_mit_gleichen_Labels()
    {
        var schema = File.ReadAllText(Infrastruktur.Repo.PrismaReferenz("schema.prisma"));
        var bloecke = System.Text.RegularExpressions.Regex.Matches(schema, @"enum\s+(\w+)\s*\{([^}]*)\}");
        Assert.That(bloecke, Has.Count.EqualTo(13));
        foreach (System.Text.RegularExpressions.Match block in bloecke)
        {
            var typ = typeof(Role).Assembly.GetType("Fortissimo.Shared." + block.Groups[1].Value);
            Assert.That(typ, Is.Not.Null, $"Enum {block.Groups[1].Value} fehlt");
            var labels = block.Groups[2].Value.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(z => !z.StartsWith("//")).ToArray();
            var erwartet = labels.Concat(SpaeterErgaenzt.GetValueOrDefault(typ!.Name) ?? []).ToArray();
            Assert.That(Enum.GetNames(typ!), Is.EqualTo(erwartet), $"Labels von {typ.Name}");
        }
    }
}
