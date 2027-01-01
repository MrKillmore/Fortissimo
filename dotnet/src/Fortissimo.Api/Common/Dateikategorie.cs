using Fortissimo.Data;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Common;

/// Loest einen Wert der Stammdaten-Kategorie "dateikategorien" zur Id auf - gemeinsame
/// Stelle fuer SpielauftraegeService.KategorieId ("Dokument") und
/// RechnungenService.KategorieId ("Rechnung").
///
/// Beide Kategoriewerte sind ueber `/stammdaten` von der Verwaltung editierbar, koennen
/// also fehlen. Daher `SingleOrDefaultAsync` mit eigenem 404: Ein blosses `SingleAsync()`
/// liesse eine `InvalidOperationException` entkommen, die Common/DatenbankFehler.cs nicht
/// kennt - aus der verstaendlichen 404 wuerde ein nackter 500.
public static class Dateikategorie
{
    public static async Task<int> Id(FortissimoDbContext db, string wert)
    {
        var gefunden = await db.StammdatenWerte.AsNoTracking()
            .Include(w => w.Kategorie)
            .SingleOrDefaultAsync(w => w.Kategorie.Key == "dateikategorien" && w.Wert == wert);
        return gefunden?.Id ?? throw HttpFehler.NichtGefunden($"Dateikategorie \"{wert}\" fehlt");
    }
}
