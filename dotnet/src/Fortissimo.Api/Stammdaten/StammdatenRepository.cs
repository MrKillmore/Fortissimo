using Fortissimo.Data;
using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Stammdaten;

public sealed class StammdatenRepository(FortissimoDbContext db)
{
    public Task<StammdatenKategorie?> FindKategorieByKey(string key) =>
        db.StammdatenKategorien.AsNoTracking().SingleOrDefaultAsync(k => k.Key == key);

    /// **Sortiert im Speicher, nicht in der Datenbank.** Ein `OrderBy` in der Abfrage
    /// ueberliesse die Reihenfolge der Sortierregel der Datenbank; die des Containers stellt
    /// Umlaute HINTER Z, und "Ämter" landete damit am Ende der Liste statt bei A (gefunden
    /// am 2026-09-15, als die Kategorie hinzukam). Die Oberflaeche sortiert deutsch - das
    /// gilt auch hier.
    public async Task<List<StammdatenKategorie>> FindAlleKategorien() =>
        [.. (await db.StammdatenKategorien.AsNoTracking().ToListAsync())
            .OrderBy(k => k.Label, StringComparer.Create(new System.Globalization.CultureInfo("de-DE"), ignoreCase: false))];

    // Formulare sehen nur aktive Werte; die Stammdaten-Pflege braucht alle, sonst liesse
    // sich ein deaktivierter Wert nie wieder einschalten.
    public Task<List<StammdatenWert>> FindWerteByKategorieId(int kategorieId, bool auchInaktive) =>
        db.StammdatenWerte.AsNoTracking()
            .Where(w => w.KategorieId == kategorieId && (auchInaktive || w.Aktiv))
            .OrderBy(w => w.Sortierung)
            .ToListAsync();

    public Task<StammdatenWert?> FindWertById(int id) => db.StammdatenWerte.SingleOrDefaultAsync(w => w.Id == id);

    public async Task<StammdatenWert> CreateWert(int kategorieId, string wert, int? sortierung, bool? aktiv)
    {
        var w = new StammdatenWert { KategorieId = kategorieId, Wert = wert, Sortierung = sortierung ?? 0, Aktiv = aktiv ?? true };
        db.StammdatenWerte.Add(w);
        await db.SaveChangesAsync();
        return w;
    }

    public async Task<StammdatenWert> UpdateWert(int id, string? wert, int? sortierung, bool? aktiv)
    {
        var w = await db.StammdatenWerte.SingleAsync(x => x.Id == id);
        if (wert is not null) w.Wert = wert;
        if (sortierung is not null) w.Sortierung = sortierung.Value;
        if (aktiv is not null) w.Aktiv = aktiv.Value;
        await db.SaveChangesAsync();
        return w;
    }
}
