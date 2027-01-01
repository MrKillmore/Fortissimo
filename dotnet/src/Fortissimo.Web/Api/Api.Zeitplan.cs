using System.Net.Http.Json;
using Fortissimo.Shared.Zeitplaene;

namespace Fortissimo.Web.Api;

/// Zeitplan der zeitgesteuerten Läufe - Teil von `Api`, siehe ApiClient.cs. Nur für Administratoren.
public sealed partial class Api
{
    /// Alle Läufe mit ihrem wirksamen Stand, nach Bezeichnung sortiert.
    public Task<List<ZeitplanAufgabeDto>> Zeitplaene() => Hole<List<ZeitplanAufgabeDto>>("zeitplan");

    /// Ändert Schalter und Takt eines Laufs (PUT, nicht PATCH: Der Rumpf ist immer vollständig).
    public async Task<ZeitplanAufgabeDto> SpeichereZeitplan(string schluessel, UpdateZeitplanDto dto)
    {
        using var antwort = await client.PutAsJsonAsync($"zeitplan/{Uri.EscapeDataString(schluessel)}", dto, Fortissimo.Shared.Json.JsonVertrag.Optionen);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<ZeitplanAufgabeDto>(Fortissimo.Shared.Json.JsonVertrag.Optionen))!;
    }

    /// Führt einen Lauf sofort aus, auch wenn er ausgeschaltet ist. Kein Rumpf, deshalb `PostAsync(..., null)`.
    public async Task<LaufErgebnisDto> FuehreZeitplanAus(string schluessel)
    {
        using var antwort = await client.PostAsync($"zeitplan/{Uri.EscapeDataString(schluessel)}/ausfuehren", null);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<LaufErgebnisDto>(Fortissimo.Shared.Json.JsonVertrag.Optionen))!;
    }
}
