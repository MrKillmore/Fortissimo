using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Pdf;
using Fortissimo.Shared.Statistik;
using Fortissimo.Shared.Termine;
using Fortissimo.Shared.Zusagen;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Zusagen eines Mitglieds - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    public Task<List<ZusageMitTerminDto>> MitgliedZusagen(int mitgliedId) =>
        Hole<List<ZusageMitTerminDto>>($"mitglieder/{mitgliedId}/zusagen");

    /// UpdateZusageDto ist kein Feld&lt;T&gt;-DTO: Status ist bei jedem Aufruf Pflicht.
    public Task<ZusageDto> ZusageStatusSetzen(int zusageId, ZusageStatus status) =>
        Aendere<ZusageDto>($"zusagen/{zusageId}", new UpdateZusageDto { Status = status });

    public Task ZusageLoeschen(int zusageId) => Entferne($"zusagen/{zusageId}");

    /// Die Anwesenheit einer einzelnen Person an einem Termin - der Gegenpart zum
    /// Massen-Endpunkt PUT termine/{id}/anwesenheit.
    public async Task AnwesenheitSetzen(int terminId, int mitgliedId, bool anwesend)
    {
        using var antwort = await client.PutAsJsonAsync(
            $"termine/{terminId}/anwesenheit/{mitgliedId}",
            new SetEinzelAnwesenheitDto { Anwesend = anwesend }, JsonVertrag.Optionen);
        await Pruefe(antwort);
    }

    /// Das Zusageverhalten eines Mitglieds. Wie alle Statistik-Endpunkte ohne Parameter
    /// ausser der Id.
    public Task<MitgliedZusageStatistikDto> MitgliedStatistik(int mitgliedId) =>
        Hole<MitgliedZusageStatistikDto>($"statistik/mitglied/{mitgliedId}");

    /// Druckt eine Bildschirmliste. Titel, Spaltenkoepfe und Zeilen kommen fertig von hier -
    /// bereits gefiltert und sortiert. Die Antwort ist **application/pdf**, kein JSON:
    /// deshalb ReadAsByteArrayAsync statt ReadFromJsonAsync.
    public async Task<byte[]> DruckeListe(string titel, List<string> spalten, List<List<string>> zeilen)
    {
        using var antwort = await client.PostAsJsonAsync(
            "pdf/liste", new DruckeListeDto { Titel = titel, Spalten = spalten, Zeilen = zeilen }, JsonVertrag.Optionen);
        await Pruefe(antwort);
        return await antwort.Content.ReadAsByteArrayAsync();
    }
}
