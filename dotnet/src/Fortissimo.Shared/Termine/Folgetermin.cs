namespace Fortissimo.Shared.Termine;

/// <summary>
/// Wann ein Termin im nächsten Jahr wieder stattfände.
///
/// **Der Wochentag zählt, nicht der Kalendertag** (Entscheidung des Nutzers vom
/// 2026-10-03): Ein Umzug, der dieses Jahr an einem Sonntag war, ist nächstes Jahr wieder
/// an einem Sonntag - und nicht an einem Montag, nur weil der 14. Juni dann auf einen
/// Montag fällt.
///
/// **In `Fortissimo.Shared`, nicht im Server:** Die Oberfläche nennt das Datum in der
/// Rückfrage ("Diesen Termin auf Sonntag, 13.06.2027 kopieren?"), der Server legt den
/// Termin damit an. Zwei Rechnungen an zwei Orten liefen auseinander, sobald eine von
/// beiden angefasst wird; an einer Stelle gerechnet kann das nicht passieren.
/// </summary>
public static class Folgetermin
{
    /// <summary>
    /// Dasselbe Datum ein Jahr später, verschoben auf den **nächstgelegenen** Tag mit
    /// demselben Wochentag. Der Versatz beträgt höchstens drei Tage, mal vor, mal zurück.
    /// </summary>
    /// <remarks>
    /// Der 29. Februar braucht keinen Sonderfall: `AddYears` legt ihn in einem Nicht-
    /// Schaltjahr von sich aus auf den 28., und die Wochentagskorrektur rechnet von dort
    /// weiter. Die Uhrzeit bleibt, wie sie war - Termine tragen ein Kalenderdatum
    /// (UTC-Mitternacht), und `AddYears`/`AddDays` fassen die Tageszeit nicht an.
    /// </remarks>
    public static DateTime ImNaechstenJahr(DateTime datum)
    {
        var selberTagNaechstesJahr = datum.AddYears(1);

        // Wie viele Tage VORWÄRTS bis zum gewünschten Wochentag? 0 heißt: passt schon.
        var vorwaerts = ((int)datum.DayOfWeek - (int)selberTagNaechstesJahr.DayOfWeek + 7) % 7;

        // Mehr als drei Tage vorwärts hieße: rückwärts ist näher. Aus +6 wird -1.
        var versatz = vorwaerts > 3 ? vorwaerts - 7 : vorwaerts;

        return selberTagNaechstesJahr.AddDays(versatz);
    }
}
