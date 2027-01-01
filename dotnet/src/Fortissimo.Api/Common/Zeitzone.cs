namespace Fortissimo.Api.Common;

/// Europe/Berlin an genau einer Stelle. Frueher stand die Deklaration an sechs Stellen
/// (ZeitplanDienst, Antwortfrist, ZusagenRepository, NachrichtenService, MeinService,
/// ErinnerungenService). Die "heute als UTC-Mitternacht"-Rechnung gehoert ausschliesslich
/// hierher: Jede eigene Kopie waere fuer sich richtig und wuerde von einer kuenftigen
/// Korrektur trotzdem uebersehen.
public static class Zeitzone
{
    public static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    /// Ein UTC-Zeitpunkt nach Europe/Berlin konvertiert. SpecifyKind statt Verlass auf den
    /// ankommenden Kind: ein in einem Test von Hand gebauter DateTime-Wert traegt haeufig
    /// Unspecified, meint hier aber denselben UTC-Zeitpunkt (wie Antwortfrist.Ende).
    public static DateTime NachBerlin(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Berlin);

    /// Der Kalendertag von `utc` in Europe/Berlin, als UTC-Mitternacht dargestellt - passend
    /// zur Speicherkonvention von Datumsspalten (ZeitstempelKonvention), keine tatsaechliche
    /// Zeitzonen-Verschiebung des Rueckgabewerts selbst. Siehe ZusagenRepository.FindKandidatenIds
    /// fuer die Falle (Winter-/Sommerzeit-Fenster), die diese Umrechnung statt eines rohen
    /// `DateTime.UtcNow.Date` vermeidet.
    public static DateTime HeuteAlsUtcMitternacht(DateTime utc) =>
        DateTime.SpecifyKind(NachBerlin(utc).Date, DateTimeKind.Utc);
}
