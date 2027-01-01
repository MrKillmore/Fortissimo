using Fortissimo.Shared.Push;
using Microsoft.JSInterop;

namespace Fortissimo.Web.Bausteine;

/// Zugang zu den Browser-Funktionen fuer Web-Push. Das Modul (`wwwroot/push.js`) wird erst
/// beim ersten Gebrauch geladen, nicht schon beim Start jeder Seite.
public sealed class Push(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? modul;

    private async Task<IJSObjectReference> Modul() => modul ??= await js.InvokeAsync<IJSObjectReference>("import", "./push.js");

    public async Task<bool> Unterstuetzt() => await (await Modul()).InvokeAsync<bool>("unterstuetzt");

    public async Task<bool> AlsAppInstalliert() => await (await Modul()).InvokeAsync<bool>("alsAppInstalliert");

    public async Task<bool> IstApple() => await (await Modul()).InvokeAsync<bool>("istApple");

    /// Das Abo dieses Geraets, falls eines besteht - die JS-Feldnamen (endpoint/p256dh/auth)
    /// stimmen bereits mit `PushAboDto` ueberein, deshalb deserialisiert der JS-Interop-Layer
    /// direkt darauf.
    public async Task<PushAboDto?> BestehendesAbo() => await (await Modul()).InvokeAsync<PushAboDto?>("bestehendesAbo");

    /// Ob das Abo dieses Geraets zum aktuellen Serverschluessel gehoert. Ein Abo auf einem
    /// alten VAPID-Paar besteht im Browser unveraendert weiter, bekommt aber nie wieder eine
    /// Meldung - ohne diese Frage behauptete die Oberflaeche, alles sei in Ordnung.
    public async Task<bool> AboPasstZumSchluessel(string vapidSchluessel) =>
        await (await Modul()).InvokeAsync<bool>("aboPasstZumSchluessel", vapidSchluessel);

    public async Task<PushAboDto> Abonniere(string vapidSchluessel) =>
        await (await Modul()).InvokeAsync<PushAboDto>("abonniere", vapidSchluessel);

    /// Ohne Parameter, wie `kuendige()` im Modul selbst: Der Browser kennt sein eigenes Abo
    /// bereits, ein `endpoint` waere hier totes Gepaeck.
    public async Task Kuendige() => await (await Modul()).InvokeVoidAsync("kuendige");

    public async ValueTask DisposeAsync()
    {
        if (modul is not null) await modul.DisposeAsync();
    }
}
