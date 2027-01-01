using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Spielauftraege;

public sealed class SpielauftraegeRepository(FortissimoDbContext db)
{
    public Task<List<Spielauftrag>> FindAll() =>
        db.Spielauftraege.AsNoTracking().Include(s => s.Termin).ToListAsync();

    public Task<Spielauftrag?> FindById(int id) => db.Spielauftraege.SingleOrDefaultAsync(s => s.Id == id);

    /// Die Dateiverknuepfungen dieses Datensatzes gehen mit - die Dateien selbst bleiben
    /// und liegen danach im freien Ablagebereich. Die Datenbank kann das nicht uebernehmen:
    /// `DateianhangVerknuepfung` ist polymorph und hat auf diesen Bezug keinen
    /// Fremdschluessel (Befund D-3). `GenericRepository.Delete` tut dasselbe fuer die sechs
    /// Entitaeten, die ueber das Grundgeruest loeschen.
    public async Task Delete(Spielauftrag eintrag)
    {
        await db.LoeseDateiverknuepfungen(nameof(Spielauftrag), eintrag.Id);
        db.Spielauftraege.Remove(eintrag);
        await db.SaveChangesAsync();
    }

    public Task<Spielauftrag?> FindByTerminId(int terminId) => db.Spielauftraege.SingleOrDefaultAsync(s => s.TerminId == terminId);

    public async Task<Spielauftrag> Create(int terminId)
    {
        var s = new Spielauftrag { TerminId = terminId, CreatedAt = DateTime.UtcNow };
        db.Spielauftraege.Add(s);
        await db.SaveChangesAsync();
        return s;
    }

    public async Task<Spielauftrag> SetzeDateianhang(int id, int dateianhangId)
    {
        var s = await db.Spielauftraege.SingleAsync(x => x.Id == id);
        s.DateianhangId = dateianhangId;
        await db.SaveChangesAsync();
        return s;
    }

    public async Task<Spielauftrag> UpdateStatus(int id, SpielauftragStatus status)
    {
        var s = await db.Spielauftraege.SingleAsync(x => x.Id == id);
        s.Status = status;
        await db.SaveChangesAsync();
        return s;
    }
}
