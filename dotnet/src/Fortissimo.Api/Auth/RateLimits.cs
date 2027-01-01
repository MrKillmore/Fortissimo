using System.Threading.RateLimiting;
using Fortissimo.Api.Common;
using Microsoft.AspNetCore.RateLimiting;

namespace Fortissimo.Api.Auth;

/// Bremse fuer die drei oeffentlichen Auth-Endpunkte: je
/// Client-IP, 15-Minuten-Fenster. Ein Mensch, der sich vertippt, merkt nichts;
/// ein Skript kommt nach den ersten zehn Versuchen nicht weiter.
public static class RateLimits
{
    public const string Login = "login", PasswortVergessen = "passwort-vergessen", PasswortZuruecksetzen = "passwort-zuruecksetzen";
    public const string Meldung = "Zu viele Versuche. Bitte in einigen Minuten erneut versuchen.";
    public static readonly TimeSpan Fenster = TimeSpan.FromMinutes(15);

    /// `faktor` (Konfiguration.RateLimitFaktor) multipliziert alle drei Grenzen - in
    /// Produktion 1 (unveraendert gegenueber Nest), in Tests hoch genug gesetzt, dass die
    /// gewoehnlichen Auth-Tests nicht versehentlich anschlagen (siehe ApiFabrik.Neu).
    public static void Einrichten(RateLimiterOptions o, int faktor)
    {
        Policy(o, Login, 10 * faktor); Policy(o, PasswortVergessen, 3 * faktor); Policy(o, PasswortZuruecksetzen, 10 * faktor);
        o.OnRejected = async (ctx, ct) => await FehlerMiddleware.Schreibe(ctx.HttpContext, 429, Meldung, "Too Many Requests");
    }

    private static void Policy(RateLimiterOptions o, string name, int limit) =>
        o.AddPolicy(name, ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unbekannt",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = Fenster, QueueLimit = 0 }));
}
