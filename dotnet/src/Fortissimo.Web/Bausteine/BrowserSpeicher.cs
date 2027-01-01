using Microsoft.JSInterop;

namespace Fortissimo.Web.Bausteine;

/// <summary>Provides the browser's <c>localStorage</c> through JavaScript interop.</summary>
/// <param name="js">The JavaScript runtime of the browser.</param>
public sealed class BrowserSpeicher(IJSRuntime js) : IBrowserSpeicher
{
    /// <inheritdoc/>
    public ValueTask<string?> Lese(string schluessel) => js.InvokeAsync<string?>("localStorage.getItem", schluessel);

    /// <inheritdoc/>
    public ValueTask Schreibe(string schluessel, string wert) => js.InvokeVoidAsync("localStorage.setItem", schluessel, wert);

    /// <inheritdoc/>
    public ValueTask Entferne(string schluessel) => js.InvokeVoidAsync("localStorage.removeItem", schluessel);
}
