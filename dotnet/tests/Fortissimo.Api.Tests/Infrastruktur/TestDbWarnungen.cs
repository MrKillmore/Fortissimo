using Fortissimo.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Api.Tests.Infrastruktur;

/// Viele Tests bauen bewusst je Fall einen eigenen ServiceProvider fuer eine eigene,
/// frische Datenbank (Isolation statt geteiltem Zustand, siehe Datenbanken.NeuLeer) - EF
/// haelt das ab 20 Instanzen im selben Prozess sonst faelschlich fuer den Bug "neue
/// Optionen bei jedem DbContext" (typisches Beispiel: `UseLoggerFactory` mit stets neuer
/// Instanz) und wirft eine Exception statt nur zu warnen.
///
/// Das ist ausschliesslich ein Testinfrastruktur-Anliegen: Produktionscode
/// (`DbContextEinrichtung.AddFortissimoDbContext`, `Program.cs`) bleibt unveraendert und
/// bekommt die Entschaerfung nicht - dort laeuft immer nur eine Verbindung, das
/// Diagnose-Signal soll dort scharf bleiben. `AddDbContext` erlaubt mehrere Aufrufe fuer
/// denselben Kontext (die Konfigurationsdelegaten werden kombiniert), daher reicht ein
/// zweiter, rein test-seitiger Aufruf, ohne die Produktionsregistrierung anzufassen.
public static class TestDbWarnungen
{
    public static IServiceCollection MitEntschaerfterEfWarnung(this IServiceCollection services) =>
        services.AddDbContext<FortissimoDbContext>(o => o.ConfigureWarnings(w => w.Log(CoreEventId.ManyServiceProvidersCreatedWarning)));
}
