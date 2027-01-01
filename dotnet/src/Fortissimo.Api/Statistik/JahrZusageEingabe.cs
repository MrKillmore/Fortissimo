using Fortissimo.Shared;

namespace Fortissimo.Api.Statistik;

/// <summary>Represents an invitation as input of the yearly overview.</summary>
/// <param name="Jahr">The year of the appointment.</param>
/// <param name="TerminId">The appointment.</param>
/// <param name="MitgliedId">The invited member.</param>
/// <param name="Status">The answer of the member.</param>
/// <param name="TerminStatus">The status of the appointment.</param>
public sealed record JahrZusageEingabe(int Jahr, int TerminId, int MitgliedId, ZusageStatus Status, TerminStatus TerminStatus);
