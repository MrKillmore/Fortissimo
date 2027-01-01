using Fortissimo.Api.Common;
using Microsoft.Extensions.Configuration;

namespace Fortissimo.Api.Tests.Infrastruktur;

/// Baut eine `Konfiguration` fuer Tests, die keinen vollen Host (`ApiFabrik`) brauchen -
/// etwa fuer Dienste, die nur `Konfiguration` injiziert bekommen. Ohne Argumente liefert
/// sie brauchbare Defaults (Pflichtfelder gesetzt, alles andere wie in Produktion);
/// einzelne Werte lassen sich gezielt ueberschreiben.
public static class TestKonfiguration
{
    public static Konfiguration Mit(params (string Schluessel, string? Wert)[] ueberschreibungen)
    {
        var werte = new Dictionary<string, string?>
        {
            ["DATABASE_URL"] = "postgresql://test:test@localhost:5432/test",
            ["JWT_ACCESS_SECRET"] = "test-access-secret-mindestens-32-zeichen!!",
            ["JWT_REFRESH_SECRET"] = "test-refresh-secret-mindestens-32-zeichen!",
        };
        foreach (var (schluessel, wert) in ueberschreibungen) werte[schluessel] = wert;

        var config = new ConfigurationBuilder().AddInMemoryCollection(werte).Build();
        return new Konfiguration(config);
    }
}
