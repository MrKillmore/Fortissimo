namespace Fortissimo.Api.Common;

/// Die Antwortfrist eines Termins - gemeinsam genutzt von der Mitgliederansicht, der
/// Erinnerungsautomatik und der Zusage-Antwort ueber den Link aus der Erinnerungsmail.
///
/// Bewusst an einer Stelle: Die Unterscheidung zwischen Stichtag und Tagesende hat schon
/// zwei Anlaeufe gekostet - erst war die Antwort am Fristtag schon gesperrt, dann wurde
/// das Datum einen Tag zu spaet angezeigt. Eine zweite Kopie dieser Rechnung wuerde
/// dieselbe Falle ein zweites Mal aufstellen.
///
/// Europe/Berlin steht ausdruecklich im Code, unabhaengig davon, in welcher Zeitzone der
/// Prozess selbst laeuft (AntwortfristTests belegt es mit einem Fall, der unter UTC oder
/// einer festen Verschiebung ein anderes Ergebnis liefern wuerde).
public static class Antwortfrist
{
    /// Der Stichtag, den die Verwaltung eingetragen hat - unveraendert, wie er in der
    /// DB steht. Ist am Termin kein `zusageAblaufdatum` gesetzt, gilt das Termindatum,
    /// sonst waere bei solchen Terminen nie eine Antwort moeglich.
    ///
    /// Regel: **rohes Datum fuer die Anzeige, normalisiertes Tagesende nur fuer den
    /// Vergleich** (siehe <see cref="Ende"/>). `datum`/`zusageAblaufdatum` stehen als
    /// UTC-Mitternacht in der DB (ein `&lt;input type="date"&gt;` kennt keine Uhrzeit) -
    /// wuerde stattdessen das Tagesende ausgeliefert, verschoebe eine lokale
    /// Datumsformatierung im Browser das Datum zeitzonenabhaengig um einen Tag nach
    /// hinten.
    public static DateTime Stichtag(DateTime datum, DateTime? zusageAblaufdatum) => zusageAblaufdatum ?? datum;

    /// Der Stichtag auf das Ende seines Kalendertags in Europe/Berlin normalisiert -
    /// **nur fuer den Vergleich**, nie fuer die Anzeige.
    ///
    /// Ohne Normalisierung waere die Frist bereits morgens am Stichtag abgelaufen, weil
    /// der Wert als Mitternacht in der DB steht. Der Kalendertag selbst wird bewusst in
    /// Europe/Berlin bestimmt (nicht UTC): passend zum "ab heute"-Gefuehl des Mitglieds,
    /// das den Stichtag in seiner eigenen (Berliner) Zeitzone liest.
    public static DateTime Ende(DateTime datum, DateTime? zusageAblaufdatum)
    {
        // Der ankommende Kind ist nicht verlaesslich: Aus der DB kommt Utc, ein im Test von
        // Hand gebauter DateTime traegt haeufig Unspecified - beides meint hier denselben
        // UTC-Zeitpunkt.
        var lokal = Zeitzone.NachBerlin(Stichtag(datum, zusageAblaufdatum));
        var tagesendeLokal = new DateTime(lokal.Year, lokal.Month, lokal.Day, 23, 59, 59, 999, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(tagesendeLokal, Zeitzone.Berlin);
    }
}
