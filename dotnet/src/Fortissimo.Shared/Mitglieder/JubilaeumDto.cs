namespace Fortissimo.Shared.Mitglieder;

/// <summary>
/// Ein Vereinsjubiläum eines aktiven Mitglieds in einem Kalenderjahr; welche Jahre zählen, steht in den Optionen.
/// </summary>
/// <param name="MitgliedId">Die Id des Mitglieds.</param>
/// <param name="Vorname">Der Vorname des Mitglieds.</param>
/// <param name="Nachname">Der Nachname des Mitglieds.</param>
/// <param name="Eintrittsdatum">Der Tag des Vereinseintritts.</param>
/// <param name="Jahr">Das Kalenderjahr, in dem das Jubiläum gefeiert wird.</param>
/// <param name="Jahre">Die Zahl der Jahre Mitgliedschaft.</param>
public sealed record JubilaeumDto(int MitgliedId, string Vorname, string Nachname, DateTime Eintrittsdatum, int Jahr, int Jahre);
