using Fortissimo.Shared.Auth;
using Fortissimo.Web.Bausteine;

namespace Fortissimo.Web.Auth;

/// Das Zugangstoken lebt nur im Arbeitsspeicher: Ein Neuladen der Seite holt sich ueber
/// das Erneuerungstoken ein neues. Das Erneuerungstoken liegt im Browserspeicher unter
/// **demselben Schluessel wie die bestehende Oberflaeche**, damit eine angemeldete
/// Sitzung beim Vergleich beider Oberflaechen nicht verloren geht.
///
/// Das Token liegt als reiner Text dort, nicht als JSON.
public sealed class TokenSpeicher(IBrowserSpeicher speicher)
{
    public const string SchluesselErneuerung = "fortissimo.refreshToken";

    public string? Zugang { get; private set; }

    /// Wird ausgeloest, wenn sich der Anmeldezustand aendert - der AuthStateProvider haengt daran.
    public event Action? Geaendert;

    public async Task SetzeBeide(TokenPaar paar)
    {
        await speicher.Schreibe(SchluesselErneuerung, paar.RefreshToken);
        SetzeZugang(paar.AccessToken);
    }

    public void SetzeZugang(string token)
    {
        Zugang = token;
        Geaendert?.Invoke();
    }

    public async Task<string?> Erneuerung() => await speicher.Lese(SchluesselErneuerung);

    public async Task Leere()
    {
        Zugang = null;
        await speicher.Entferne(SchluesselErneuerung);
        Geaendert?.Invoke();
    }
}
