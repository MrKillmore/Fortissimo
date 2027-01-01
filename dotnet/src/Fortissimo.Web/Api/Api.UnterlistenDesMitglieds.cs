using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Erziehungsberechtigungen;
using Fortissimo.Shared.Instrumentenzuordnungen;
using Fortissimo.Shared.Json;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Unterlisten des Mitglieds - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    public Task<List<InstrumentenzuordnungDto>> Instrumentenzuordnungen(int mitgliedId) =>
        Hole<List<InstrumentenzuordnungDto>>($"mitglieder/{mitgliedId}/instrumentenzuordnungen");

    public async Task<InstrumentenzuordnungDto> InstrumentenzuordnungAnlegen(int mitgliedId,
        CreateInstrumentenzuordnungDto dto)
    {
        using var antwort = await client.PostAsJsonAsync(
            $"mitglieder/{mitgliedId}/instrumentenzuordnungen", dto, JsonVertrag.Optionen);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<InstrumentenzuordnungDto>(JsonVertrag.Optionen))!;
    }

    public Task InstrumentenzuordnungLoeschen(int id) => Entferne($"instrumentenzuordnungen/{id}");

    public Task<List<ErziehungsberechtigungDto>> Erziehungsberechtigte(int kindId) =>
        Hole<List<ErziehungsberechtigungDto>>($"mitglieder/{kindId}/erziehungsberechtigte");

    public async Task<ErziehungsberechtigungDto> ErziehungsberechtigungAnlegen(int kindId,
        CreateErziehungsberechtigungDto dto)
    {
        using var antwort = await client.PostAsJsonAsync(
            $"mitglieder/{kindId}/erziehungsberechtigte", dto, JsonVertrag.Optionen);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<ErziehungsberechtigungDto>(JsonVertrag.Optionen))!;
    }

    public Task ErziehungsberechtigungLoeschen(int id) => Entferne($"erziehungsberechtigungen/{id}");
}
