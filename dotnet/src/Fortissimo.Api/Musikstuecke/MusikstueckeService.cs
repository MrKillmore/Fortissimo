using Fortissimo.Api.Common;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Musikstuecke;

namespace Fortissimo.Api.Musikstuecke;

public sealed class MusikstueckeService(MusikstueckeRepository repository)
    : BaseService<Musikstueck, MusikstueckDto, CreateMusikstueckDto, UpdateMusikstueckDto, int>(repository)
{
    protected override string Bezeichnung => "Musikstück";

    protected override MusikstueckDto Zu(Musikstueck m) => new(
        m.Id, m.AltId, m.Titel, m.Komponist, m.Arrangeur, m.Verlag, m.GenreId, m.VortragsartId, m.Repertoire,
        m.Schwierigkeitsgrad, m.DauerMinuten, m.Taktart, m.Tonart, m.CreatedAt);

    protected override Musikstueck Auf(CreateMusikstueckDto dto) => new()
    {
        Titel = dto.Titel, Komponist = dto.Komponist, Arrangeur = dto.Arrangeur, Verlag = dto.Verlag,
        GenreId = dto.GenreId, VortragsartId = dto.VortragsartId, Repertoire = dto.Repertoire ?? false,
        Schwierigkeitsgrad = dto.Schwierigkeitsgrad, DauerMinuten = dto.DauerMinuten, Taktart = dto.Taktart,
        Tonart = dto.Tonart,
    };

    /// Titel (Pflichttext) und VortragsartId (Pflicht-Fremdschluessel) lassen sich nicht auf
    /// null setzen; alle uebrigen Felder sind echte Nullable-Spalten und werden auch bei
    /// explizitem null uebernommen, also geloescht.
    protected override Task Uebernehmen(Musikstueck m, UpdateMusikstueckDto dto)
    {
        if (dto.Titel.Gesetzt) m.Titel = dto.Titel.Wert!;
        if (dto.Komponist.Gesetzt) m.Komponist = dto.Komponist.Wert;
        if (dto.Arrangeur.Gesetzt) m.Arrangeur = dto.Arrangeur.Wert;
        if (dto.Verlag.Gesetzt) m.Verlag = dto.Verlag.Wert;
        if (dto.GenreId.Gesetzt) m.GenreId = dto.GenreId.Wert;
        if (dto.VortragsartId.Gesetzt) m.VortragsartId = dto.VortragsartId.Wert!.Value;
        if (dto.Repertoire is { Gesetzt: true, Wert: not null }) m.Repertoire = dto.Repertoire.Wert.Value;
        if (dto.Schwierigkeitsgrad.Gesetzt) m.Schwierigkeitsgrad = dto.Schwierigkeitsgrad.Wert;
        if (dto.DauerMinuten.Gesetzt) m.DauerMinuten = dto.DauerMinuten.Wert;
        if (dto.Taktart.Gesetzt) m.Taktart = dto.Taktart.Wert;
        if (dto.Tonart.Gesetzt) m.Tonart = dto.Tonart.Wert;
        return Task.CompletedTask;
    }
}
