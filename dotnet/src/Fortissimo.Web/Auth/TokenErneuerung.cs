using System.Net.Http.Json;
using Fortissimo.Shared.Auth;
using Fortissimo.Shared.Json;

namespace Fortissimo.Web.Auth;

public interface ITokenErneuerung
{
    Task<bool> Erneuere();
}

/// Holt ein neues Zugangstoken. Bewusst ueber einen **eigenen** HttpClient ohne
/// AuthHandler: Sonst riefe die Erneuerung sich bei einem 401 selbst auf.
///
/// Das Tor sorgt dafuer, dass mehrere gleichzeitig abgelehnte Anfragen zusammen genau eine
/// Erneuerung ausloesen - die Uebersichtsseite laedt mehrere Endpunkte nebeneinander, und
/// jedes ueberzaehlige Refresh setzt serverseitig ein neues Erneuerungstoken.
public sealed class TokenErneuerung(IHttpClientFactory fabrik, TokenSpeicher speicher) : ITokenErneuerung
{
    public const string RohClient = "roh";

    private readonly SemaphoreSlim tor = new(1, 1);

    public async Task<bool> Erneuere()
    {
        var vorher = speicher.Zugang;
        await tor.WaitAsync();
        try
        {
            // Ein anderer Aufrufer war schneller - dessen Ergebnis gilt auch fuer uns.
            if (!ReferenceEquals(speicher.Zugang, vorher)) return speicher.Zugang is not null;

            var erneuerung = await speicher.Erneuerung();
            if (erneuerung is null) return false;

            var client = fabrik.CreateClient(RohClient);
            using var antwort = await client.PostAsJsonAsync(
                "auth/refresh", new RefreshDto { RefreshToken = erneuerung }, JsonVertrag.Optionen);
            if (!antwort.IsSuccessStatusCode)
            {
                await speicher.Leere();
                return false;
            }

            var neu = await antwort.Content.ReadFromJsonAsync<AccessTokenAntwort>(JsonVertrag.Optionen);
            if (neu is null)
            {
                await speicher.Leere();
                return false;
            }

            speicher.SetzeZugang(neu.AccessToken);
            return true;
        }
        finally
        {
            tor.Release();
        }
    }
}
