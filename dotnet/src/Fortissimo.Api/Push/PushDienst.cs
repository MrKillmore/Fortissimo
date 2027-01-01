using Fortissimo.Api.Common;
using Fortissimo.Api.Protokoll;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Fortissimo.Api.Push;

/// Web-Push an die Geraete eines Benutzers. Nur ein Anstupser {titel, text, ziel};
/// der Inhalt bleibt im Postfach (Sperrbildschirm). Ohne VAPID-Schluessel still abgeschaltet.
public sealed class PushDienst : IPush
{
    private readonly FortissimoDbContext db;
    private readonly IProtokoll protokoll;
    private readonly ILogger<PushDienst> logger;
    private readonly PushKonfiguration konfig;
    private readonly PushServiceClient? client;

    // Die VAPID-Pruefung (samt Warnung ohne Schluessel) laeuft einmalig im Singleton
    // `PushKonfiguration`, nicht bei jeder - wegen `AddHttpClient<IPush, PushDienst>` immer
    // transienten - PushDienst-Instanz neu. Der `HttpClient` kommt weiterhin je Instanz von
    // der IHttpClientFactory (Pooling/DNS-Refresh).
    public PushDienst(FortissimoDbContext db, IProtokoll protokoll, PushKonfiguration konfig, ILogger<PushDienst> logger, HttpClient http)
    {
        this.db = db; this.protokoll = protokoll; this.logger = logger; this.konfig = konfig;
        if (konfig.Authentifizierung is not null)
            client = new PushServiceClient(http) { DefaultAuthentication = konfig.Authentifizierung };
    }

    public bool IstAktiv => client is not null;
    public string? OeffentlicherSchluessel => konfig.OeffentlicherSchluessel;

    public async Task Abonniere(int userId, PushAboDaten abo)
    {
        var vorhanden = await db.PushAbos.SingleOrDefaultAsync(a => a.Endpoint == abo.Endpoint);
        if (vorhanden is null) db.PushAbos.Add(new PushAbo { UserId = userId, Endpoint = abo.Endpoint, P256dh = abo.P256dh, Auth = abo.Auth });
        else { vorhanden.UserId = userId; vorhanden.P256dh = abo.P256dh; vorhanden.Auth = abo.Auth; }
        await db.SaveChangesAsync();
    }

    public Task Kuendige(int userId, string endpoint) =>
        db.PushAbos.Where(a => a.UserId == userId && a.Endpoint == endpoint).ExecuteDeleteAsync();

    public async Task<int> SendeAn(int userId, PushMeldung meldung)
    {
        if (client is null) return 0;
        var abos = await db.PushAbos.AsNoTracking().Where(a => a.UserId == userId).ToListAsync();
        var nutzlast = JsonSerializer.Serialize(meldung.Ziel is null ? new { titel = meldung.Titel, text = meldung.Text } : (object)new { titel = meldung.Titel, text = meldung.Text, ziel = meldung.Ziel });
        var erreicht = 0;
        foreach (var abo in abos)
        {
            try
            {
                var sub = new PushSubscription { Endpoint = abo.Endpoint };
                sub.SetKey(PushEncryptionKeyName.P256DH, abo.P256dh);
                sub.SetKey(PushEncryptionKeyName.Auth, abo.Auth);
                await client.RequestPushMessageDeliveryAsync(sub, new PushMessage(nutzlast));
                erreicht++;
            }
            catch (PushServiceClientException ex) when (ex.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Gone)
            {
                await db.PushAbos.Where(a => a.Endpoint == abo.Endpoint).ExecuteDeleteAsync();
                logger.LogInformation("Abgelaufenes Push-Abo entfernt ({Status})", (int)ex.StatusCode);
            }
            catch (Exception ex)
            {
                var status = (ex as PushServiceClientException)?.StatusCode;
                logger.LogWarning("Push an ein Geraet fehlgeschlagen ({Status})", status?.ToString() ?? "unbekannt");
                await ProtokolliereWarnungOhneZuStoeren(status, ex);
            }
        }
        return erreicht;
    }

    /// Ein kaputtes Protokoll darf den Versand an die uebrigen Geraete nicht abbrechen.
    /// Statt echtem Fire-and-Forget - das denselben `db`-Kontext wie `ProtokollService`
    /// parallel zur naechsten Schleifeniteration benutzen wuerde - bleibt der Aufruf
    /// sequenziell, faengt aber jede eigene Ausnahme selbst ab und loggt sie nur.
    private async Task ProtokolliereWarnungOhneZuStoeren(System.Net.HttpStatusCode? status, Exception ex)
    {
        try
        {
            await protokoll.Warnung(ProtokollBereich.PUSH, $"Push-Meldung fehlgeschlagen (Status {(status is null ? "unbekannt" : ((int)status).ToString())})", ex.Message);
        }
        catch (Exception protokollFehler)
        {
            logger.LogError(protokollFehler, "Protokolleintrag zur Push-Warnung konnte nicht geschrieben werden");
        }
    }
}
