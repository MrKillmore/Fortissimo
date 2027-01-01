using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Terminarten;

public sealed class TerminartenRepository(FortissimoDbContext db) : GenericRepository<Terminart, int>(db)
{
    protected override IQueryable<Terminart> Abfrage() =>
        Db.Set<Terminart>().Include(t => t.TerminartMindestbesetzung)
            .OrderBy(t => t.Sortierung).ThenBy(t => t.Wert);

    /// Mit Unterliste, weil `Uebernehmen` sie ersetzt - ohne das Include kaeme sie leer an
    /// und der PATCH loeschte die Mindestbesetzung stillschweigend.
    protected override Task<Terminart?> Laden(int id) =>
        Db.Set<Terminart>().Include(t => t.TerminartMindestbesetzung).SingleOrDefaultAsync(t => t.Id == id);
}
