namespace Fortissimo.Shared.Termine;

/// <summary>
/// Der Auftrag, mehrere Termine von Hand auf „abgeschlossen“ zu setzen.
/// </summary>
/// <param name="Ids">Die Ids der Termine.</param>
public sealed record TermineAbschliessenDto(List<int> Ids);
