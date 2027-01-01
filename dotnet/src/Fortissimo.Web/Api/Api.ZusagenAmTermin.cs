using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Erinnerungen;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Termine;
using Fortissimo.Shared.Zusagen;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Zusagen am Termin - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    public Task ZusageAnlegen(int terminId, int mitgliedId) =>
        Poste($"termine/{terminId}/zusagen", new CreateZusageDto { MitgliedId = mitgliedId });

    public Task<GeneriereErgebnisDto> ZusagenErzeugen(int terminId, bool nurSpielterminteilnehmer) =>
        Poste<GeneriereErgebnisDto>($"termine/{terminId}/zusagen/generieren", new GeneriereZusagenDto { NurSpielterminteilnehmer = nurSpielterminteilnehmer });

    /// Der Endpunkt antwortet mit einem anonymen Objekt `{ geloescht }` - deshalb dieser
    /// kleine Record statt eines DTO in Fortissimo.Shared: Er gehoert zur Antwortform GENAU
    /// DIESES Aufrufs und nirgendwo sonst hin.
    ///
    /// Es ist der EINZIGE Loeschaufruf mit Antwortkoerper: Die Oberflaeche meldet
    /// "n Zusagen entfernt" und braucht die Zahl dafuer. Alle uebrigen DELETE antworten
    /// seit v3.1.31 mit 204 (Befund B2).
    private sealed record LoeschErgebnis(int Geloescht);

    public async Task<int> AlleZusagenLoeschen(int terminId)
    {
        using var antwort = await client.DeleteAsync($"termine/{terminId}/zusagen");
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<LoeschErgebnis>(JsonVertrag.Optionen))?.Geloescht ?? 0;
    }

    public Task<List<int>> Anwesenheit(int terminId) => Hole<List<int>>($"termine/{terminId}/anwesenheit");

    /// Der SAMMEL-Endpunkt: Die ganze Anwesenheitsliste eines Termins auf einmal. Das
    /// Gegenstueck zum Einzel-Endpunkt `AnwesenheitSetzen(terminId, mitgliedId, anwesend)`,
    /// den der Zusagen-Reiter des MITGLIEDS benutzt - hier braucht es die Sammelform, weil
    /// "Zugesagte abhaken" fuenfzig Haken auf einmal setzt.
    ///
    /// `SetAnwesenheitDto.MitgliedIds` traegt `[ArrayEindeutig]`: Eine Id doppelt im Rumpf
    /// ergibt eine 400. Der Aufrufer haelt die Menge deshalb in einem HashSet.
    public async Task AnwesenheitSetzen(int terminId, IReadOnlyList<int> mitgliedIds)
    {
        using var antwort = await client.PutAsJsonAsync($"termine/{terminId}/anwesenheit",
            new SetAnwesenheitDto { MitgliedIds = [.. mitgliedIds] }, JsonVertrag.Optionen);
        await Pruefe(antwort);
    }

    /// Erinnert die Mitglieder mit offener, faelliger Zusage an diesen einen Termin.
    /// Der Endpunkt nimmt keinen Rumpf - deshalb `PostAsync(..., null)`.
    public async Task<ErinnerungenFuerTerminDto> ErinnereTermin(int terminId)
    {
        using var antwort = await client.PostAsync($"erinnerungen/termin/{terminId}", null);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<ErinnerungenFuerTerminDto>(JsonVertrag.Optionen))!;
    }

    public Task<TerminDto> TerminAendern(int id, UpdateTerminDto dto) =>
        Aendere<TerminDto>($"termine/{id}", dto);
}
