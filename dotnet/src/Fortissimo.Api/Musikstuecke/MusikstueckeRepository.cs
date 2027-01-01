using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;

namespace Fortissimo.Api.Musikstuecke;

public sealed class MusikstueckeRepository(FortissimoDbContext db) : GenericRepository<Musikstueck, int>(db)
{
    protected override IQueryable<Musikstueck> Abfrage() => Db.Set<Musikstueck>().OrderBy(m => m.Titel);
}
