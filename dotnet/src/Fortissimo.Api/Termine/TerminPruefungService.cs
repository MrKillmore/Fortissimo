using Fortissimo.Data;
using Fortissimo.Shared;
using Fortissimo.Shared.Termine;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Termine;

/// <summary>
/// Findet vergangene Termine, die noch nicht abgeschlossen sind (auch ältere – Altfälle schließt man gesammelt ab): Status nicht „durchgeführt“, keine Anwesenheiten oder eine fehlende bzw. offene Rechnung.
/// </summary>
/// <param name="db">Der Datenbankkontext.</param>
public sealed class TerminPruefungService(FortissimoDbContext db)
{
    /// <summary>
    /// Liefert die auffälligen vergangenen Termine bis gestern; stornierte und abgeschlossene Termine fallen nie auf.
    /// </summary>
    /// <param name="heute">Der Tag, vor dem ein Termin liegen muss, um als vergangen zu gelten.</param>
    /// <returns>Eine Task mit den auffälligen Terminen, neueste zuerst.</returns>
    public async Task<List<TerminPruefungDto>> Liste(DateTime heute)
    {
        var grenze = DateTime.SpecifyKind(heute.Date, DateTimeKind.Utc);
        var zeilen = await db.Termine.AsNoTracking()
            .Where(t => t.Datum < grenze && t.Status != TerminStatus.STORNIERT && t.Status != TerminStatus.ABGESCHLOSSEN)
            .Select(t => new
            {
                t.Id, t.Bezeichnung, t.Datum, t.Status, t.PreisCent,
                HatAnwesenheit = t.TerminAnwesenheit.Any(),
                Rechnung = t.Rechnung == null ? (RechnungStatus?)null : t.Rechnung.Status,
            })
            .OrderByDescending(t => t.Datum)
            .ToListAsync();

        return zeilen
            .Select(t => (Termin: t, Befund: TerminPruefregeln.Pruefe(t.Status, t.PreisCent, t.HatAnwesenheit, t.Rechnung)))
            .Where(x => x.Befund.HatBefund)
            .Select(x => new TerminPruefungDto(
                x.Termin.Id, x.Termin.Bezeichnung, x.Termin.Datum, x.Termin.Status,
                x.Befund.StatusOffen, x.Befund.OhneAnwesenheit, x.Befund.RechnungFehlt, x.Befund.RechnungOffen))
            .ToList();
    }
}
