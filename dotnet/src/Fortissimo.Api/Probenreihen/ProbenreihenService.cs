using Fortissimo.Api.Common;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Probenreihen;

namespace Fortissimo.Api.Probenreihen;

public sealed class ProbenreihenService(ProbenreihenRepository repository)
    : BaseService<Probenreihe, ProbenreiheDto, CreateProbenreiheDto, UpdateProbenreiheDto, int>(repository)
{
    protected override string Bezeichnung => "Probenreihe";

    protected override ProbenreiheDto Zu(Probenreihe p) =>
        new(p.Id, p.Wert, p.Wochentag, p.Startzeit, p.Endzeit, p.Probenort, p.Sortierung, p.Aktiv);

    protected override Probenreihe Auf(CreateProbenreiheDto dto) => new()
    {
        Wert = dto.Wert, Wochentag = dto.Wochentag, Startzeit = dto.Startzeit, Endzeit = dto.Endzeit,
        Probenort = dto.Probenort, Sortierung = dto.Sortierung ?? 0,
    };

    /// Wochentag, Startzeit, Endzeit und Probenort sind echte Nullable-Spalten und lassen
    /// sich ueber ein gesetztes null loeschen. Der Schutz gegen "gesetzt, aber null" gehoert
    /// nur auf Sortierung und Aktiv: Beide sind NOT NULL mit Datenbank-Vorgabewert, ein
    /// durchgelassenes null waere dort ein EF-Fehler beim Speichern.
    protected override Task Uebernehmen(Probenreihe p, UpdateProbenreiheDto dto)
    {
        if (dto.Wert.Gesetzt) p.Wert = dto.Wert.Wert!; // FeldMindestlaenge garantiert: nicht null
        if (dto.Wochentag.Gesetzt) p.Wochentag = dto.Wochentag.Wert;
        if (dto.Startzeit.Gesetzt) p.Startzeit = dto.Startzeit.Wert;
        if (dto.Endzeit.Gesetzt) p.Endzeit = dto.Endzeit.Wert;
        if (dto.Probenort.Gesetzt) p.Probenort = dto.Probenort.Wert;
        if (dto.Sortierung is { Gesetzt: true, Wert: not null }) p.Sortierung = dto.Sortierung.Wert.Value;
        if (dto.Aktiv is { Gesetzt: true, Wert: not null }) p.Aktiv = dto.Aktiv.Wert.Value;
        return Task.CompletedTask;
    }
}
