using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Json;
using Fortissimo.Shared;
using Fortissimo.Web.Common;
using CreateEinzelprobeDto = Fortissimo.Shared.Einzelproben.CreateEinzelprobeDto;
using EinzelprobeDto = Fortissimo.Shared.Einzelproben.EinzelprobeDto;
using ProbenAnwesenheitDto = Fortissimo.Shared.Einzelproben.SetAnwesenheitDto;
using UpdateEinzelprobeDto = Fortissimo.Shared.Einzelproben.UpdateEinzelprobeDto;

namespace Fortissimo.Web.Api;

/// Einzelproben - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    /// Die Einzeltermine einer Probenreihe, aufsteigend nach Datum (EinzelprobenService).
    public Task<List<EinzelprobeDto>> Einzelproben(int probenreiheId) =>
        Hole<List<EinzelprobeDto>>($"probenreihen/{probenreiheId}/einzelproben");

    /// Nur das Datum: `Status` faellt serverseitig auf STATTFINDEND, die drei Textfelder
    /// bleiben leer - alles Weitere setzt man beim Bearbeiten.
    public Task<EinzelprobeDto> EinzelprobeAnlegen(int probenreiheId, DateTime datum) =>
        Poste<EinzelprobeDto>($"probenreihen/{probenreiheId}/einzelproben", new CreateEinzelprobeDto { Datum = datum });

    public Task<EinzelprobeDto> Einzelprobe(int id) => Hole<EinzelprobeDto>($"einzelproben/{id}");

    public Task<EinzelprobeDto> EinzelprobeAendern(int id, UpdateEinzelprobeDto dto) =>
        Aendere<EinzelprobeDto>($"einzelproben/{id}", dto);

    /// Antwortet mit einem ANONYMEN `{ success: true }` - es gibt dafuer keinen Record in
    /// Fortissimo.Shared. Die Antwort wird deshalb verworfen, wie bei `DateianhangLoeschen`.
    public Task EinzelprobeLoeschen(int id) => Entferne($"einzelproben/{id}");

    /// Eine NACKTE Liste von Mitglied-Ids, kein Objekt drumherum - wie bei
    /// `Anwesenheit(terminId)`. Heisst `ProbenAnwesenheit`, weil der kurze Name fuer den
    /// TERMIN vergeben ist; zwei Ueberladungen mit derselben Signatur `(int)` waeren
    /// ohnehin nicht unterscheidbar.
    public Task<List<int>> ProbenAnwesenheit(int einzelprobeId) =>
        Hole<List<int>>($"einzelproben/{einzelprobeId}/anwesenheit");

    /// Die ganze Anwesenheitsliste auf einmal - PUT, nicht PATCH: Was nicht drin steht, war
    /// nicht da. `MitgliedIds` traegt `[ArrayEindeutig]`; eine Id doppelt ergibt eine 400,
    /// deshalb haelt der Aufrufer die Menge in einem HashSet. Antwortet mit dem anonymen
    /// `{ success: true }`.
    public async Task ProbenAnwesenheitSetzen(int einzelprobeId, IReadOnlyList<int> mitgliedIds)
    {
        using var antwort = await client.PutAsJsonAsync($"einzelproben/{einzelprobeId}/anwesenheit",
            new ProbenAnwesenheitDto { MitgliedIds = [.. mitgliedIds] }, JsonVertrag.Optionen);
        await Pruefe(antwort);
    }
}
