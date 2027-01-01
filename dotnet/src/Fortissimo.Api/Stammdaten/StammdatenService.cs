using Fortissimo.Api.Common;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Stammdaten;

namespace Fortissimo.Api.Stammdaten;

public sealed class StammdatenService(StammdatenRepository repository)
{
    public async Task<List<StammdatenKategorieDto>> ListKategorien() =>
        (await repository.FindAlleKategorien()).Select(k => new StammdatenKategorieDto(k.Id, k.Key, k.Label)).ToList();

    public async Task<List<StammdatenWertDto>> ListWerte(string kategorieKey, bool auchInaktive)
    {
        var kategorie = await repository.FindKategorieByKey(kategorieKey)
            ?? throw HttpFehler.NichtGefunden($"Stammdaten-Kategorie \"{kategorieKey}\" existiert nicht");
        return (await repository.FindWerteByKategorieId(kategorie.Id, auchInaktive)).Select(Zu).ToList();
    }

    public async Task<StammdatenWertDto> CreateWert(string kategorieKey, CreateWertDto dto)
    {
        var kategorie = await repository.FindKategorieByKey(kategorieKey)
            ?? throw HttpFehler.NichtGefunden($"Stammdaten-Kategorie \"{kategorieKey}\" existiert nicht");
        return Zu(await repository.CreateWert(kategorie.Id, dto.Wert, dto.Sortierung, dto.Aktiv));
    }

    public async Task<StammdatenWertDto> UpdateWert(int id, UpdateWertDto dto)
    {
        _ = await repository.FindWertById(id) ?? throw HttpFehler.NichtGefunden($"Stammdaten-Wert {id} existiert nicht");
        return Zu(await repository.UpdateWert(
            id, dto.Wert.Gesetzt ? dto.Wert.Wert : null, dto.Sortierung.Gesetzt ? dto.Sortierung.Wert : null,
            dto.Aktiv.Gesetzt ? dto.Aktiv.Wert : null));
    }

    private static StammdatenWertDto Zu(StammdatenWert w) => new(w.Id, w.KategorieId, w.Wert, w.Sortierung, w.Aktiv);
}
