using Fortissimo.Api.Common;
using Lib.Net.Http.WebPush.Authentication;

namespace Fortissimo.Api.Push;

/// Liest die VAPID-Konfiguration einmalig (als Singleton, siehe Program.cs), statt dass
/// jede `PushDienst`-Instanz sie erneut ausliest: `AddHttpClient&lt;IPush, PushDienst&gt;`
/// registriert `PushDienst` als typisierten Client, und typisierte Clients sind immer
/// transient. Ohne diese Ausgliederung liefe die VAPID-Pruefung samt Warnung bei jeder
/// Anfrage neu - eine Installation ohne Schluessel loggte eine Warnung pro Seitenaufruf
/// statt einer beim Start.
public sealed class PushKonfiguration
{
    /// Kein Geheimnis - der Browser braucht ihn fuers Abo.
    public string? OeffentlicherSchluessel { get; }
    public VapidAuthentication? Authentifizierung { get; }
    public bool IstAktiv => Authentifizierung is not null;

    public PushKonfiguration(Konfiguration konfig, ILogger<PushKonfiguration> logger)
    {
        if (string.IsNullOrEmpty(konfig.VapidPublicKey) || string.IsNullOrEmpty(konfig.VapidPrivateKey))
        {
            logger.LogWarning("Ohne VAPID_PUBLIC_KEY/VAPID_PRIVATE_KEY sind Push-Meldungen abgeschaltet");
            return;
        }
        OeffentlicherSchluessel = konfig.VapidPublicKey;
        Authentifizierung = new VapidAuthentication(konfig.VapidPublicKey, konfig.VapidPrivateKey) { Subject = $"mailto:{konfig.MailAbsender}" };
    }
}
