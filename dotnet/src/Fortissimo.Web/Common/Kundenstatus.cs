using Fortissimo.Shared;

namespace Fortissimo.Web.Common;

/// Die deutschen Beschriftungen des Kundenstatus. Eigene Klasse und nicht eine statische
/// Methode auf der Seite `Kunden`: deren Klassenname ist zugleich der Namensraum
/// `Fortissimo.Shared.Kunden`, ein qualifizierter Zugriff liefe in CS0118.
public static class Kundenstatus
{
    public static string Text(KundeStatus status) =>
        status == KundeStatus.KUNDE ? "Kunde" : "Erstanfrage";

    /// In der Reihenfolge der Klappliste - dieselbe wie im Enum.
    public static IReadOnlyList<KundeStatus> Alle => [KundeStatus.ERSTANFRAGE, KundeStatus.KUNDE];
}
