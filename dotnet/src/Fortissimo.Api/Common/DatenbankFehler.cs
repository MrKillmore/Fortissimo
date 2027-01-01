using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Fortissimo.Api.Common;

/// Entspricht dem PrismaExceptionFilter: bekannte DB-Fehler werden zu 4xx.
public static class DatenbankFehler
{
    public static HttpFehler? Uebersetze(Exception ex, string methode)
    {
        if (ex is DbUpdateConcurrencyException) return HttpFehler.NichtGefunden("Datensatz nicht gefunden");
        if (ex is not DbUpdateException { InnerException: PostgresException pg }) return null;
        return pg.SqlState switch
        {
            "23505" => HttpFehler.Konflikt($"Ein Eintrag mit diesem Wert existiert bereits ({Felder(pg.ConstraintName)})"),
            "23503" => methode == "DELETE"
                ? HttpFehler.Konflikt("Datensatz kann nicht gelöscht werden, da er noch verknüpft ist")
                : HttpFehler.Ungueltig("Verknüpfter Datensatz existiert nicht"),
            _ => HttpFehler.Ungueltig("Die Anfrage konnte nicht verarbeitet werden"),
        };
    }

    /// "User_email_key" -> "email"; "StammdatenWert_kategorieId_wert_key" -> "kategorieId, wert".
    private static string Felder(string? constraint)
    {
        if (string.IsNullOrEmpty(constraint)) return "Feld";
        var teile = constraint.Split('_');
        if (teile.Length < 3) return "Feld";
        return string.Join(", ", teile[1..^1]);
    }
}
