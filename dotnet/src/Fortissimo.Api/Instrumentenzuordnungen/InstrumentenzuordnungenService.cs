using Fortissimo.Api.Common;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Instrumentenzuordnungen;

namespace Fortissimo.Api.Instrumentenzuordnungen;

public sealed class InstrumentenzuordnungenService(InstrumentenzuordnungenRepository repository)
{
    public async Task<List<InstrumentenzuordnungDto>> FindAllForMitglied(int mitgliedId) =>
        (await repository.FindAllForMitglied(mitgliedId)).Select(Zu).ToList();

    public async Task<InstrumentenzuordnungDto> Create(int mitgliedId, CreateInstrumentenzuordnungDto dto) =>
        Zu(await repository.Create(mitgliedId, dto));

    public async Task<InstrumentenzuordnungDto> Update(int id, UpdateInstrumentenzuordnungDto dto)
    {
        var i = await repository.Update(id, dto) ?? throw HttpFehler.NichtGefunden($"Instrumentenzuordnung {id} existiert nicht");
        return Zu(i);
    }

    public async Task Delete(int id)
    {
        _ = await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Instrumentenzuordnung {id} existiert nicht");
        await repository.Delete(id);
    }

    private static InstrumentenzuordnungDto Zu(Instrumentenzuordnung i) =>
        new(i.Id, i.MitgliedId, i.VortragsartId, i.InstrumententypId, i.Stimme);
}
