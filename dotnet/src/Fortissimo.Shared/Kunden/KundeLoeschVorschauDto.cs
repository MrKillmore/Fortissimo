namespace Fortissimo.Shared.Kunden;

/// <summary>Represents what is attached to a customer and whether the customer may be deleted.</summary>
/// <param name="Loeschbar">A value indicating whether no open appointment blocks the deletion.</param>
/// <param name="OffeneTermine">The requested or confirmed appointments that block the deletion.</param>
/// <param name="Durchgefuehrt">The number of performed appointments.</param>
/// <param name="Abgeschlossen">The number of completed appointments.</param>
/// <param name="Storniert">The number of cancelled appointments.</param>
/// <param name="Rechnungen">The number of invoices of these appointments.</param>
/// <param name="Spielauftraege">The number of performance contracts of these appointments.</param>
/// <param name="Dateien">The number of files that are deleted with the customer.</param>
/// <param name="PreisOhneRechnung">The number of performed appointments with a price but without an invoice.</param>
public sealed record KundeLoeschVorschauDto(
    bool Loeschbar,
    List<KundeOffenerTerminDto> OffeneTermine,
    int Durchgefuehrt,
    int Abgeschlossen,
    int Storniert,
    int Rechnungen,
    int Spielauftraege,
    int Dateien,
    int PreisOhneRechnung);
