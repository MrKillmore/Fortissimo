using Microsoft.JSInterop;

namespace Fortissimo.Web.Bausteine;

/// Die Reihenfolge einer Liste, so wie der Benutzer sie zuletzt gesehen hat - gefiltert und
/// sortiert. Die Detailseite liest sie, um "vorheriger"/"naechster" anzubieten (siehe
/// Bausteine/Blaettern).
///
/// **sessionStorage, nicht localStorage**: Die Reihenfolge gehoert zu diesem Tab und dieser
/// Sitzung; ein anderer Tab hat womoeglich einen anderen Filter. `ISpaltenspeicher` liegt
/// dagegen bewusst im localStorage - eine Spaltenauswahl soll den Tab ueberleben.
public interface IReihenfolgespeicher
{
    Task Speichere(string speicherId, IReadOnlyList<int> kennungen);

    /// `null` heisst "nichts gemerkt" - dann blaettert die Detailseite ueber ihren Ersatz.
    Task<IReadOnlyList<int>?> Lade(string speicherId);
}

public sealed class Reihenfolgespeicher(IJSRuntime js) : IReihenfolgespeicher
{
    private static string Schluessel(string speicherId) => $"fortissimo.reihenfolge.{speicherId}";

    /// Ein voller oder gesperrter Speicher (privater Modus) darf die Liste nicht umreissen -
    /// dann gibt es eben kein Blaettern.
    public async Task Speichere(string speicherId, IReadOnlyList<int> kennungen)
    {
        try
        {
            await js.InvokeVoidAsync("sessionStorage.setItem", Schluessel(speicherId), string.Join(',', kennungen));
        }
        catch (Exception)
        {
            // bewusst still
        }
    }

    public async Task<IReadOnlyList<int>?> Lade(string speicherId)
    {
        try
        {
            var roh = await js.InvokeAsync<string?>("sessionStorage.getItem", Schluessel(speicherId));
            if (string.IsNullOrEmpty(roh)) return null;
            return [.. roh.Split(',').Select(t => int.TryParse(t, out var z) ? z : -1).Where(z => z >= 0)];
        }
        catch (Exception)
        {
            return null;
        }
    }
}
