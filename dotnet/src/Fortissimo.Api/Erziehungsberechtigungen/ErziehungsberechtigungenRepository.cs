using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Erziehungsberechtigungen;

public sealed class ErziehungsberechtigungenRepository(FortissimoDbContext db)
{
    public Task<List<Erziehungsberechtigung>> FindAllForKind(int kindId) =>
        db.Erziehungsberechtigungen.AsNoTracking().Include(e => e.Erziehungsberechtigter)
            .Where(e => e.KindId == kindId).ToListAsync();

    public Task<Erziehungsberechtigung?> FindById(int id) => db.Erziehungsberechtigungen.SingleOrDefaultAsync(e => e.Id == id);

    public Task<Erziehungsberechtigung?> FindByKindUndErziehungsberechtigter(int kindId, int erziehungsberechtigterId) =>
        db.Erziehungsberechtigungen.AsNoTracking()
            .SingleOrDefaultAsync(e => e.KindId == kindId && e.ErziehungsberechtigterId == erziehungsberechtigterId);

    public async Task<Erziehungsberechtigung> Create(int kindId, int erziehungsberechtigterId)
    {
        var e = new Erziehungsberechtigung { KindId = kindId, ErziehungsberechtigterId = erziehungsberechtigterId };
        db.Erziehungsberechtigungen.Add(e);
        await db.SaveChangesAsync();
        return (await db.Erziehungsberechtigungen.AsNoTracking().Include(x => x.Erziehungsberechtigter)
            .SingleAsync(x => x.Id == e.Id));
    }

    public async Task Delete(int id) => await db.Erziehungsberechtigungen.Where(x => x.Id == id).ExecuteDeleteAsync();

    public Task<bool> MitgliedExists(int id) => db.Mitglieder.AsNoTracking().AnyAsync(m => m.Id == id);
}
