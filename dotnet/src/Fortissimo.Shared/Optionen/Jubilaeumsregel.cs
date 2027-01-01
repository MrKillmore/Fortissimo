namespace Fortissimo.Shared.Optionen;

/// <summary>Provides the rules for anniversary years, shared by the page and the server.</summary>
public static class Jubilaeumsregel
{
    /// <summary>The greatest number of anniversary years.</summary>
    public const int Anzahl = 5;

    /// <summary>The smallest allowed year.</summary>
    public const int Kleinstes = 1;

    /// <summary>The greatest allowed year.</summary>
    public const int Groesstes = 100;

    /// <summary>Checks anniversary years.</summary>
    /// <param name="jahre">The years to check.</param>
    /// <returns>A German message that describes the first violation, or <see langword="null"/> if the years are valid.</returns>
    public static string? Fehler(IReadOnlyCollection<int> jahre)
    {
        if (jahre.Count > Anzahl) return $"Höchstens {Anzahl} Jubiläumsjahre sind möglich.";
        if (jahre.Any(j => j is < Kleinstes or > Groesstes)) return $"Jubiläumsjahre liegen zwischen {Kleinstes} und {Groesstes}.";
        if (jahre.Distinct().Count() != jahre.Count) return "Jedes Jubiläumsjahr darf nur einmal vorkommen.";
        return null;
    }
}
