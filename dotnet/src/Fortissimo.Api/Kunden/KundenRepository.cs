using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;

namespace Fortissimo.Api.Kunden;

/// Reiner Datenzugriff: CRUD kommt aus dem Grundgeruest, hier steht nur noch die
/// Standardsortierung. Die Abbildung zwischen DTO und Entitaet liegt im Service.
public sealed class KundenRepository(FortissimoDbContext db) : GenericRepository<Kunde, int>(db)
{
    /// Nach Namen, weil die Kundenliste alphabetisch gelesen wird.
    protected override IQueryable<Kunde> Abfrage() => Db.Set<Kunde>().OrderBy(k => k.Name);
}
