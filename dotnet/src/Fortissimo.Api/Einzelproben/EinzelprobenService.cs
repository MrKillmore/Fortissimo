using Fortissimo.Api.Common;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Einzelproben;

namespace Fortissimo.Api.Einzelproben;

public sealed class EinzelprobenService(EinzelprobenRepository repository)
{
    public async Task<List<EinzelprobeDto>> FindAllForProbenreihe(int probenreiheId) =>
        (await repository.FindAllForProbenreihe(probenreiheId)).Select(Zu).ToList();

    public async Task<EinzelprobeDto> Create(int probenreiheId, CreateEinzelprobeDto dto) =>
        Zu(await repository.Create(probenreiheId, dto));

    public async Task<EinzelprobeDto> Update(int id, UpdateEinzelprobeDto dto)
    {
        var e = await repository.Update(id, dto) ?? throw HttpFehler.NichtGefunden($"Einzelprobe {id} existiert nicht");
        return Zu(e);
    }

    public async Task Delete(int id)
    {
        _ = await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Einzelprobe {id} existiert nicht");
        await repository.Delete(id);
    }

    public async Task<EinzelprobeDto> FindById(int id) =>
        Zu(await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Einzelprobe {id} existiert nicht"));

    public async Task<List<int>> GetAnwesenheit(int einzelprobeId)
    {
        _ = await repository.FindById(einzelprobeId) ?? throw HttpFehler.NichtGefunden($"Einzelprobe {einzelprobeId} existiert nicht");
        return await repository.FindAnwesendeMitgliedIds(einzelprobeId);
    }

    public async Task SetAnwesenheit(int einzelprobeId, List<int> mitgliedIds)
    {
        _ = await repository.FindById(einzelprobeId) ?? throw HttpFehler.NichtGefunden($"Einzelprobe {einzelprobeId} existiert nicht");
        await repository.SetAnwesenheit(einzelprobeId, mitgliedIds);
    }

    private static EinzelprobeDto Zu(Einzelprobe e) => new(
        e.Id, e.ProbenreiheId, e.Datum, e.Status, e.AbweichenderProbenort, e.SonderausruestungsHinweis, e.Probenplan, e.CreatedAt);
}
