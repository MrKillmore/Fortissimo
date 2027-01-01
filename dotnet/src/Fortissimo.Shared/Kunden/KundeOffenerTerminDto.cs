namespace Fortissimo.Shared.Kunden;

/// <summary>Represents an open appointment that blocks the deletion of a customer.</summary>
/// <param name="Id">The appointment id.</param>
/// <param name="Bezeichnung">The title of the appointment.</param>
/// <param name="Datum">The date of the appointment.</param>
/// <param name="Status">The status of the appointment.</param>
public sealed record KundeOffenerTerminDto(int Id, string Bezeichnung, DateTime Datum, TerminStatus Status);
