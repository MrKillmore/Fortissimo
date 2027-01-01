namespace Fortissimo.Shared.Statistik;

/// <summary>Represents the invitations of one member together with the neighbors in the list.</summary>
/// <param name="MitgliedId">The member.</param>
/// <param name="Name">The name of the member.</param>
/// <param name="Zaehler">Acceptances, or absences despite acceptance.</param>
/// <param name="Nenner">The number of listed invitations.</param>
/// <param name="VorherigesMitgliedId">The member listed before, if any.</param>
/// <param name="NaechstesMitgliedId">The member listed after, if any.</param>
/// <param name="Zeilen">The invitations, newest first.</param>
public sealed record ZusagenDetailDto(
    int MitgliedId, string Name, int Zaehler, int Nenner,
    int? VorherigesMitgliedId, int? NaechstesMitgliedId, List<ZusageDetailZeileDto> Zeilen);
