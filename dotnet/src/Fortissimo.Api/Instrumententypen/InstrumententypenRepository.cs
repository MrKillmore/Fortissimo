using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Instrumententypen;

public sealed class InstrumententypenRepository(FortissimoDbContext db) : GenericRepository<Instrumententyp, int>(db)
{
    protected override IQueryable<Instrumententyp> Abfrage() =>
        Db.Set<Instrumententyp>().Include(i => i.Vortragsart)
            .OrderBy(i => i.Sortierung).ThenBy(i => i.Wert);

    /// Mit den Vortragsarten, weil `Uebernehmen` sie abgleicht - ohne das Include saehe es
    /// eine leere Zuordnung und entfernte alle bestehenden.
    protected override Task<Instrumententyp?> Laden(int id) =>
        Db.Set<Instrumententyp>().Include(i => i.Vortragsart).SingleOrDefaultAsync(i => i.Id == id);
}
