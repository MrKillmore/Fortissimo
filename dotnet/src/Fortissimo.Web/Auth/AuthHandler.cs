using System.Net;
using System.Net.Http.Headers;

namespace Fortissimo.Web.Auth;

/// Setzt das Zugangstoken in jede Anfrage und erneuert es bei einer abgelehnten Anfrage
/// **genau einmal**.
public sealed class AuthHandler(TokenSpeicher speicher, ITokenErneuerung erneuerung) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
    {
        // Vor dem ersten Senden puffern: Nach dem Senden ist der Inhaltsstrom verbraucht und
        // die Wiederholung ginge ohne Rumpf hinaus.
        var rumpf = anfrage.Content is null ? null : await anfrage.Content.ReadAsByteArrayAsync(ct);

        Kopf(anfrage);
        var antwort = await base.SendAsync(anfrage, ct);

        // /auth/login und /auth/refresh antworten selbst mit 401, wenn die Daten nicht
        // stimmen - das ist eine Antwort, kein abgelaufenes Token.
        if (antwort.StatusCode != HttpStatusCode.Unauthorized || IstAnmeldung(anfrage)) return antwort;
        if (!await erneuerung.Erneuere()) return antwort;

        antwort.Dispose();
        using var zweite = Kopiere(anfrage, rumpf);
        Kopf(zweite);
        return await base.SendAsync(zweite, ct);
    }

    private void Kopf(HttpRequestMessage anfrage) =>
        anfrage.Headers.Authorization = speicher.Zugang is { } t ? new AuthenticationHeaderValue("Bearer", t) : null;

    /// Genau die beiden anonymen Endpunkte, nicht jedes /auth/: `POST
    /// auth/passwort-aendern` verlangt selbst ein gueltiges Token und soll bei einem
    /// abgelaufenen erneuern duerfen wie jeder andere Endpunkt auch.
    private static bool IstAnmeldung(HttpRequestMessage anfrage) =>
        anfrage.RequestUri?.AbsolutePath is { } pfad
        && (pfad.EndsWith("/auth/login", StringComparison.Ordinal)
            || pfad.EndsWith("/auth/refresh", StringComparison.Ordinal));

    /// Eine HttpRequestMessage laesst sich kein zweites Mal senden.
    private static HttpRequestMessage Kopiere(HttpRequestMessage vorlage, byte[]? rumpf)
    {
        var neu = new HttpRequestMessage(vorlage.Method, vorlage.RequestUri);
        if (rumpf is not null)
        {
            neu.Content = new ByteArrayContent(rumpf);
            foreach (var kopf in vorlage.Content!.Headers)
                neu.Content.Headers.TryAddWithoutValidation(kopf.Key, kopf.Value);
        }
        foreach (var kopf in vorlage.Headers)
            neu.Headers.TryAddWithoutValidation(kopf.Key, kopf.Value);
        foreach (var eigenschaft in vorlage.Options)
            ((IDictionary<string, object?>)neu.Options)[eigenschaft.Key] = eigenschaft.Value;
        return neu;
    }
}
