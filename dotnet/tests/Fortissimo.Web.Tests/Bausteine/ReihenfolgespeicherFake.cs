using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// `IReihenfolgespeicher` als Woerterbuch - wie SpaltenspeicherFake fuer ISpaltenspeicher.
/// Der echte Speicher schreibt in die sessionStorage des Browsers, die es in bUnit nicht
/// gibt (JSInterop.Mode = Loose liefert dort nur Standardwerte zurueck).
public sealed class ReihenfolgespeicherFake : IReihenfolgespeicher
{
    public Dictionary<string, IReadOnlyList<int>> Stand { get; } = [];

    public Task Speichere(string speicherId, IReadOnlyList<int> kennungen)
    {
        Stand[speicherId] = kennungen;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<int>?> Lade(string speicherId) =>
        Task.FromResult(Stand.TryGetValue(speicherId, out var wert) ? wert : null);
}
