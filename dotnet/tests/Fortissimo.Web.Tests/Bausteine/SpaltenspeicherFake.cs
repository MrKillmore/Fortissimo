using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// Attrappe fuer ISpaltenspeicher - ein Woerterbuch statt echtem Browserspeicher.
/// TabelleTests und SpaltenspeicherTests brauchen dieselbe Attrappe, deshalb eine eigene
/// Datei statt einer privaten Klasse in nur einer der beiden Testklassen.
public sealed class SpaltenspeicherFake : ISpaltenspeicher
{
    private readonly Dictionary<string, SpaltenStand> werte = [];

    public Task<SpaltenStand> Lade(string speicherId) =>
        Task.FromResult(werte.TryGetValue(speicherId, out var stand) ? stand : SpaltenStand.Leer());

    public Task Speichere(string speicherId, SpaltenStand stand)
    {
        werte[speicherId] = stand;
        return Task.CompletedTask;
    }
}
