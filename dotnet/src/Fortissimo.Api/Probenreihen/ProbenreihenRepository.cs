using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;

namespace Fortissimo.Api.Probenreihen;

public sealed class ProbenreihenRepository(FortissimoDbContext db) : GenericRepository<Probenreihe, int>(db)
{
    protected override IQueryable<Probenreihe> Abfrage() => Db.Set<Probenreihe>().OrderBy(p => p.Sortierung);
}
