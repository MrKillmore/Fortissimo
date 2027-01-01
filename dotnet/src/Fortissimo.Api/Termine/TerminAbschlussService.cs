using Fortissimo.Data;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Termine;

/// <summary>
/// Setzt einen Termin selbst auf „abgeschlossen“, sobald er durchgeführt ist, Anwesenheiten gepflegt sind und eine Rechnung (sofern ein Preis besteht) bezahlt oder storniert ist.
/// </summary>
/// <remarks>
/// Wird nach jeder Änderung aufgerufen, die den Zustand beeinflusst (Termin, Anwesenheit, Rechnung). Damit ist die Reihenfolge egal –
/// auch ein Kunde, der vor dem Auftritt bezahlt, führt beim Setzen auf „durchgeführt“ zum Abschluss. Es gibt keine Rückstellung:
/// Wird später etwas geändert, bleibt der Termin abgeschlossen, bis jemand den Status ändert.
/// </remarks>
/// <param name="db">Der Datenbankkontext.</param>
public sealed class TerminAbschlussService(FortissimoDbContext db)
{
    /// <summary>
    /// Schließt den Termin ab, wenn die Regeln es verlangen.
    /// </summary>
    /// <param name="terminId">Die Id des Termins.</param>
    /// <returns>Eine Task mit <see langword="true"/>, wenn der Termin jetzt abgeschlossen wurde; andernfalls <see langword="false"/>.</returns>
    public async Task<bool> PruefeUndSchliesse(int terminId)
    {
        var termin = await db.Termine.AsNoTracking().Where(t => t.Id == terminId)
            .Select(t => new
            {
                t.Status, t.PreisCent,
                HatAnwesenheit = t.TerminAnwesenheit.Any(),
                Rechnung = t.Rechnung == null ? (RechnungStatus?)null : t.Rechnung.Status,
            })
            .SingleOrDefaultAsync();
        if (termin is null || !TerminPruefregeln.SchliesstSichAb(termin.Status, termin.PreisCent, termin.HatAnwesenheit, termin.Rechnung))
            return false;

        await db.Termine.Where(t => t.Id == terminId && t.Status == TerminStatus.DURCHGEFUEHRT)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TerminStatus.ABGESCHLOSSEN));
        return true;
    }

    /// <summary>
    /// Setzt die genannten Termine von Hand auf „abgeschlossen“ (für Altfälle, die nie über Rechnung und Anwesenheit verwaltet wurden); stornierte Termine bleiben unberührt.
    /// </summary>
    /// <param name="terminIds">Die Ids der Termine.</param>
    /// <returns>Eine Task mit der Zahl der Termine, die jetzt abgeschlossen sind.</returns>
    public async Task<int> SchliesseAb(IReadOnlyCollection<int> terminIds)
    {
        var ids = terminIds.Distinct().ToList();
        return await db.Termine
            .Where(t => ids.Contains(t.Id) && t.Status != TerminStatus.STORNIERT)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TerminStatus.ABGESCHLOSSEN));
    }
}
