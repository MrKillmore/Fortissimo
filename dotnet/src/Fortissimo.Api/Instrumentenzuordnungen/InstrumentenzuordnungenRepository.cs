using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Instrumentenzuordnungen;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Instrumentenzuordnungen;

public sealed class InstrumentenzuordnungenRepository(FortissimoDbContext db)
{
    public Task<List<Instrumentenzuordnung>> FindAllForMitglied(int mitgliedId) =>
        db.Instrumentenzuordnungen.AsNoTracking().Where(i => i.MitgliedId == mitgliedId).ToListAsync();

    public Task<Instrumentenzuordnung?> FindById(int id) => db.Instrumentenzuordnungen.SingleOrDefaultAsync(i => i.Id == id);

    public async Task<Instrumentenzuordnung> Create(int mitgliedId, CreateInstrumentenzuordnungDto dto)
    {
        var i = new Instrumentenzuordnung
        {
            MitgliedId = mitgliedId, VortragsartId = dto.VortragsartId!.Value,
            InstrumententypId = dto.InstrumententypId!.Value, Stimme = dto.Stimme!.Value,
        };
        db.Instrumentenzuordnungen.Add(i);
        await db.SaveChangesAsync();
        return i;
    }

    /// Gibt `null` zurueck, wenn es die Zeile nicht gibt - **ein** Datenbankzugriff
    /// statt zweier. Bis v3.1.32 pruefte der Dienst vorher mit `FindById`, verwarf das
    /// Ergebnis und liess hier dieselbe Zeile ein zweites Mal laden. `BaseService` haelt
    /// die Regel seit jeher fest ("das Repository meldet ueber null zurueck, dass es die
    /// Entitaet nicht gab"); sechs Update-Pfade ausserhalb davon taten das Gegenteil
    /// (Befund B4).
    public async Task<Instrumentenzuordnung?> Update(int id, UpdateInstrumentenzuordnungDto dto)
    {
        var i = await db.Instrumentenzuordnungen.SingleOrDefaultAsync(x => x.Id == id);
        if (i is null) return null;
        if (dto.VortragsartId.Gesetzt) i.VortragsartId = dto.VortragsartId.Wert!.Value;
        if (dto.InstrumententypId.Gesetzt) i.InstrumententypId = dto.InstrumententypId.Wert!.Value;
        if (dto.Stimme.Gesetzt) i.Stimme = dto.Stimme.Wert!.Value;
        await db.SaveChangesAsync();
        return i;
    }

    public async Task Delete(int id)
    {
        await db.Instrumentenzuordnungen.Where(x => x.Id == id).ExecuteDeleteAsync();
    }
}
