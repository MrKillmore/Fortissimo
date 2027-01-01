using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// <summary>Represents an in-memory browser storage for tests.</summary>
public sealed class BrowserSpeicherFake : IBrowserSpeicher
{
    /// <summary>Represents the stored values by key.</summary>
    private readonly Dictionary<string, string> werte = [];

    /// <inheritdoc/>
    public ValueTask<string?> Lese(string schluessel) => ValueTask.FromResult(werte.GetValueOrDefault(schluessel));

    /// <inheritdoc/>
    public ValueTask Schreibe(string schluessel, string wert)
    {
        werte[schluessel] = wert;
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask Entferne(string schluessel)
    {
        werte.Remove(schluessel);
        return ValueTask.CompletedTask;
    }
}
