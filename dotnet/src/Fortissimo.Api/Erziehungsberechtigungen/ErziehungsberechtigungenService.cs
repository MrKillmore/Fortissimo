using Fortissimo.Api.Common;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Erziehungsberechtigungen;

namespace Fortissimo.Api.Erziehungsberechtigungen;

public sealed class ErziehungsberechtigungenService(ErziehungsberechtigungenRepository repository)
{
    public async Task<List<ErziehungsberechtigungDto>> FindAllForKind(int kindId) =>
        (await repository.FindAllForKind(kindId)).Select(Zu).ToList();

    public async Task<ErziehungsberechtigungDto> Create(int kindId, int erziehungsberechtigterId)
    {
        if (kindId == erziehungsberechtigterId)
            throw HttpFehler.Ungueltig("Ein Mitglied kann nicht sein eigener Erziehungsberechtigter sein");
        if (!await repository.MitgliedExists(kindId))
            throw HttpFehler.NichtGefunden($"Mitglied {kindId} existiert nicht");
        if (!await repository.MitgliedExists(erziehungsberechtigterId))
            throw HttpFehler.NichtGefunden($"Mitglied {erziehungsberechtigterId} existiert nicht");
        var bestehend = await repository.FindByKindUndErziehungsberechtigter(kindId, erziehungsberechtigterId);
        if (bestehend is not null) throw HttpFehler.Ungueltig("Diese Verknüpfung besteht bereits");
        return Zu(await repository.Create(kindId, erziehungsberechtigterId));
    }

    public async Task Delete(int id)
    {
        _ = await repository.FindById(id) ?? throw HttpFehler.NichtGefunden($"Erziehungsberechtigung {id} existiert nicht");
        await repository.Delete(id);
    }

    private static ErziehungsberechtigungDto Zu(Erziehungsberechtigung e) => new(
        e.Id, e.KindId, e.ErziehungsberechtigterId,
        new ErziehungsberechtigterKurzDto(e.Erziehungsberechtigter.Id, e.Erziehungsberechtigter.Vorname,
            e.Erziehungsberechtigter.Nachname, e.Erziehungsberechtigter.Mitgliedsnummer));
}
