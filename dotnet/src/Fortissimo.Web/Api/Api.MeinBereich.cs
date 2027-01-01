using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Mein;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Mein Bereich - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    public Task<List<MeinTerminDto>> MeineTermine() => Hole<List<MeinTerminDto>>("mein/termine");

    public Task SetzeZusage(int zusageId, ZusageStatus status) =>
        Aendere($"mein/zusagen/{zusageId}", new UpdateMeineZusageDto { Status = status });

    /// Die eigene Terminliste als PDF, kein JSON.
    public async Task<byte[]> TerminlisteDrucken()
    {
        using var antwort = await client.GetAsync("mein/termine/liste");
        await Pruefe(antwort);
        return await antwort.Content.ReadAsByteArrayAsync();
    }

    /// Liefert eine ICS-Datei, kein JSON.
    public async Task<byte[]> TerminKalender(int zusageId)
    {
        using var antwort = await client.GetAsync($"mein/termine/{zusageId}/kalender");
        await Pruefe(antwort);
        return await antwort.Content.ReadAsByteArrayAsync();
    }

    /// **Eine Liste, seit ein Mitglied in mehreren Reihen proben kann** (2026-09-15). Wer in
    /// keiner Reihe ist, bekommt `[]` - die frueheren 204 samt `LiesOderNichts` gibt es hier
    /// nicht mehr, weil eine leere Liste ein gewoehnlicher Rumpf ist.
    public Task<List<MeineProbenDto>> MeineProben() => Hole<List<MeineProbenDto>>("mein/proben");

    /// Das Notenarchiv, lesend. Es hängt an keinem Mitglied - Noten gehören dem Verein.
    public Task<List<MeinMusikstueckDto>> MeineNoten() => Hole<List<MeinMusikstueckDto>>("mein/noten");

    /// Holt eine Notendatei.
    ///
    /// **Über den ApiClient und nicht als `href` am Verweis**: Der Endpunkt verlangt eine
    /// Anmeldung, und ein gewöhnlicher Verweis schickt keinen Zugangstoken mit - er käme
    /// mit 401 zurück. Denselben Weg geht die Dateiliste der Verwaltung; gespeichert wird
    /// anschließend über `Bausteine/Dateien`.
    public async Task<byte[]> NotendateiInhalt(int dateiId)
    {
        using var antwort = await client.GetAsync($"mein/noten/dateien/{dateiId}");
        await Pruefe(antwort);
        return await antwort.Content.ReadAsByteArrayAsync();
    }

    public Task<List<MeineNachrichtDto>> MeineNachrichten() =>
        Hole<List<MeineNachrichtDto>>("mein/nachrichten");

    public Task<List<MeinVerzeichnisEintragDto>> Verzeichnis() =>
        Hole<List<MeinVerzeichnisEintragDto>>("mein/verzeichnis");

    public Task<MeineGesendeteNachrichtDto> SendeNachricht(CreateMeineNachrichtDto dto) =>
        Poste<MeineGesendeteNachrichtDto>("mein/nachrichten", dto);

    public Task<MeinProfilDto> MeinProfil() => Hole<MeinProfilDto>("mein/profil");

    public Task<MeinProfilDto> UpdateProfil(UpdateProfilDto dto) =>
        Aendere<MeinProfilDto>("mein/profil", dto);

    /// [AllowAnonymous] auf dem Controller, aber der AuthHandler haengt trotzdem den
    /// Access-Token an - das schadet nicht, ein Zweitclient waere hier Overengineering.
}
