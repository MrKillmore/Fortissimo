using Fortissimo.Api.Common;
using Fortissimo.Shared.Version;
using Microsoft.Extensions.Logging;

namespace Fortissimo.Api.Version;

/// Versionsnummer und Aenderungsverlauf der laufenden Installation.
///
/// Beide kommen aus Dateien im Projektverzeichnis (VERSION, CHANGELOG.md), die
/// tools/release.sh pflegt und der Backend-Build ins Image kopiert. Das Backend
/// ist die einzige Quelle - das Frontend fragt sie ab, statt eine eigene Nummer
/// einzubacken, die bei einem halben Rollout abweichen koennte.
///
/// Einmal beim Start gelesen: Die Dateien aendern sich nur mit einem neuen Image.
/// Gesucht wird sowohl ab dem Arbeitsverzeichnis (Container: Dateien liegen neben
/// der DLL) als auch - aufwaerts laufend, max. 8 Ebenen - ab AppContext.BaseDirectory
/// (Tests: die DLL liegt tief unter bin/Debug/...).
public sealed class VersionService
{
    private const int MaxEbenen = 8;
    private readonly VersionsInfo info;
    private readonly ChangelogAbschnitt[] verlauf;

    public VersionService(ILogger<VersionService> logger, Konfiguration konfig)
    {
        var version = Lies("VERSION", logger)?.Trim();
        info = new VersionsInfo(
            string.IsNullOrEmpty(version) ? "unbekannt" : version,
            konfig.Vereinsname);
        verlauf = Changelog.Parse(Lies("CHANGELOG.md", logger) ?? "").ToArray();
        logger.LogInformation("Fortissimo Version {Version}", info.Version);
    }

    public VersionsInfo Get() => info;

    /// Der Aenderungsverlauf - nur fuer Angemeldete, siehe VersionController.
    public ChangelogAbschnitt[] Verlauf() => verlauf;

    private static string? Lies(string name, ILogger logger)
    {
        foreach (var start in Startverzeichnisse())
        {
            var dir = new DirectoryInfo(start);
            for (var i = 0; i <= MaxEbenen && dir is not null; i++, dir = dir.Parent)
            {
                var pfad = Path.Combine(dir.FullName, name);
                if (File.Exists(pfad)) return File.ReadAllText(pfad);
            }
        }
        logger.LogWarning("{Name} nicht gefunden - Version bleibt unbekannt", name);
        return null;
    }

    private static IEnumerable<string> Startverzeichnisse()
    {
        yield return AppContext.BaseDirectory;
        yield return Directory.GetCurrentDirectory();
    }
}
