using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared.Dateianhaenge;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Dateianhaenge;

public sealed class DateianhaengeRepository(FortissimoDbContext db)
{
    // `nurFreie` ersetzt einen zugleich angegebenen entityType/entityId-Filter, statt ihn
    // zusaetzlich einzuschraenken (was ohne Treffer bliebe). kategorieId bleibt davon
    // unberuehrt.
    //
    // Seit v3.1.0 filtert der Entitaetsbezug ueber die Verknuepfungstabelle: "frei" heisst
    // jetzt "hat GAR KEINE Verknuepfung", nicht mehr "beide Spalten sind null".
    public Task<List<Dateianhang>> FindMany(ListDateianhaengeQueryDto filter)
    {
        var q = MitVerknuepfungen(db.Dateianhaenge.AsNoTracking());
        if (filter.NurFreie == true)
        {
            q = q.Where(d => d.Verknuepfungen.Count == 0);
        }
        else
        {
            // Beide Teile muessen auf DIESELBE Verknuepfung passen - zwei getrennte
            // Bedingungen faenden eine Datei, die an "Termin 7" und an "Kunde 3" haengt,
            // auch unter "Kunde 7".
            if (filter.EntityType is not null && filter.EntityId is not null)
                q = q.Where(d => d.Verknuepfungen.Any(v => v.EntityType == filter.EntityType && v.EntityId == filter.EntityId));
            else if (filter.EntityType is not null)
                q = q.Where(d => d.Verknuepfungen.Any(v => v.EntityType == filter.EntityType));
            else if (filter.EntityId is not null)
                q = q.Where(d => d.Verknuepfungen.Any(v => v.EntityId == filter.EntityId));
        }
        if (filter.KategorieId is not null) q = q.Where(d => d.KategorieId == filter.KategorieId);
        return q.OrderByDescending(d => d.HochgeladenAm).ToListAsync();
    }

    /// Die Verknuepfungen kommen immer mit: Sie stehen in jeder Antwort des Moduls, und ohne
    /// Include waere die Liste still leer statt sichtbar falsch.
    private static IQueryable<Dateianhang> MitVerknuepfungen(IQueryable<Dateianhang> quelle) =>
        quelle.Include(d => d.Verknuepfungen);

    public Task<Dateianhang?> FindById(int id) =>
        MitVerknuepfungen(db.Dateianhaenge).SingleOrDefaultAsync(d => d.Id == id);

    public async Task<Dateianhang> Create(Dateianhang eintrag)
    {
        db.Dateianhaenge.Add(eintrag);
        await db.SaveChangesAsync();
        return eintrag;
    }

    public async Task Speichere() => await db.SaveChangesAsync();

    public async Task Delete(Dateianhang eintrag)
    {
        db.Dateianhaenge.Remove(eintrag);
        await db.SaveChangesAsync();
    }
}
