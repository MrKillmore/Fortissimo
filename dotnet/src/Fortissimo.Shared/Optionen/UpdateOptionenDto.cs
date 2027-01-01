namespace Fortissimo.Shared.Optionen;

/// <summary>Represents a change of the options.</summary>
/// <param name="Jubilaeumsjahre">The new anniversary years; an empty list means that there are none.</param>
public sealed record UpdateOptionenDto(List<int>? Jubilaeumsjahre);
