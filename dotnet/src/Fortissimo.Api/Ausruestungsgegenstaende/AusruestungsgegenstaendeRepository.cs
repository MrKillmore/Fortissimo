using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;

namespace Fortissimo.Api.Ausruestungsgegenstaende;

public sealed class AusruestungsgegenstaendeRepository(FortissimoDbContext db)
    : GenericRepository<Ausruestungsgegenstand, int>(db)
{
    /// Nach Inventarnummer, dann nach Id - ein Gegenstand ohne Inventarnummer soll nicht
    /// bei jedem Aufruf an einer anderen Stelle stehen.
    protected override IQueryable<Ausruestungsgegenstand> Abfrage() =>
        Db.Set<Ausruestungsgegenstand>().OrderBy(a => a.Inventarnummer).ThenBy(a => a.Id);
}
