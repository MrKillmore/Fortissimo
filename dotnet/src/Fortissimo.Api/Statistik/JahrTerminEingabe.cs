using Fortissimo.Shared;

namespace Fortissimo.Api.Statistik;

/// <summary>Represents an appointment as input of the yearly overview.</summary>
/// <param name="Datum">The calendar day of the appointment.</param>
/// <param name="Status">The status of the appointment.</param>
/// <param name="PreisCent">The agreed price in cents.</param>
/// <param name="Rechnung">The status of the invoice, if any.</param>
public sealed record JahrTerminEingabe(DateTime Datum, TerminStatus Status, int? PreisCent, RechnungStatus? Rechnung);
