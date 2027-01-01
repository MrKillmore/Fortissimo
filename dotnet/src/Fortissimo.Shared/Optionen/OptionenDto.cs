namespace Fortissimo.Shared.Optionen;

/// <summary>Represents the options of this installation.</summary>
/// <param name="Jubilaeumsjahre">The years of membership that count as an anniversary, ascending.</param>
public sealed record OptionenDto(List<int> Jubilaeumsjahre);
