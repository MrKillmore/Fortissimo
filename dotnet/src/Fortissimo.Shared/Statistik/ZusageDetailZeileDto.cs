namespace Fortissimo.Shared.Statistik;

/// <summary>Represents one invitation behind a member's quota.</summary>
/// <param name="TerminId">The appointment.</param>
/// <param name="Datum">The calendar day of the appointment.</param>
/// <param name="Bezeichnung">The name of the appointment.</param>
/// <param name="Status">The answer of the member.</param>
/// <param name="Anwesend">Whether the member attended.</param>
public sealed record ZusageDetailZeileDto(int TerminId, DateTime Datum, string Bezeichnung, ZusageStatus Status, bool Anwesend);
