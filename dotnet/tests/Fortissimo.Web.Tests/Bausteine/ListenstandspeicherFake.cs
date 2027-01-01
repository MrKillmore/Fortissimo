using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Tests.Bausteine;

/// Merkt sich den Listenstand im Speicher statt im sessionStorage - wie der
/// SpaltenspeicherFake daneben.
public sealed class ListenstandspeicherFake : IListenstandspeicher
{
    private readonly Dictionary<string, Listenstand> werte = [];

    private readonly TaskCompletionSource freigabe = new();

    /// Gesetzt antwortet `Lade` erst nach `Freigeben()` - so wie der echte sessionStorage,
    /// der ueber JS-Interop laeuft und NICHT synchron zurueckkommt. Genau daran hing ein
    /// Fehler, den kein Test sah: Blazor rendert die Komponente am `await` schon einmal,
    /// und dieser erste Aufbau ist der einzige, bei dem MudTable `InitialDirection` liest.
    public bool Verzoegert { get; set; }

    public void Freigeben() => freigabe.TrySetResult();

    public async Task<Listenstand> Lade(string speicherId)
    {
        if (Verzoegert) await freigabe.Task;
        return werte.TryGetValue(speicherId, out var stand) ? stand : Listenstand.Leer;
    }

    public Task Speichere(string speicherId, Listenstand stand)
    {
        if (stand.Bemerkenswert) werte[speicherId] = stand;
        else werte.Remove(speicherId);
        return Task.CompletedTask;
    }

    /// Nur für die Tests: den Stand setzen, als käme man aus einem Formular zurück.
    public void Setze(string speicherId, Listenstand stand) => werte[speicherId] = stand;
}
