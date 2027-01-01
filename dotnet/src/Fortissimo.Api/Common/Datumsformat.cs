namespace Fortissimo.Api.Common;

/// Die deutsche Tagesdatum-Formatierung (`TT.MM.JJJJ`) an einer Stelle.
///
/// Gilt fuer ein reines Kalenderdatum ohne Uhrzeit (UTC-Mitternacht in der DB, siehe
/// ZeitstempelKonvention): die Kalenderfelder werden unveraendert formatiert, ohne
/// Zeitzonenumrechnung. Ein echter Zeitstempel (z. B. Rechnung.CreatedAt) muss VOR dem
/// Aufruf erst nach Europe/Berlin konvertiert werden (siehe Zeitzone.NachBerlin), sonst
/// zeigt ein kurz nach Mitternacht (Berlin) erzeugter Wert noch den Vortag.
public static class Datumsformat
{
    public static string Tagesdatum(DateTime d) => $"{d.Day:D2}.{d.Month:D2}.{d.Year:D4}";
}
