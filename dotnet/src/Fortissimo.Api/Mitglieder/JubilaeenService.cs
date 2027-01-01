using Fortissimo.Api.Erinnerungen;
using Fortissimo.Data;
using Fortissimo.Shared.Mitglieder;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Mitglieder;

/// <summary>
/// Ermittelt die Vereinsjubiläen aktiver Mitglieder für das laufende und das nächste Jahr.
/// </summary>
/// <param name="db">Der Datenbankkontext.</param>
public sealed class JubilaeenService(FortissimoDbContext db)
{
    /// <summary>
    /// Liefert die Jubiläen des Jahres von <paramref name="heute"/> und des Folgejahres.
    /// </summary>
    /// <param name="heute">Der Tag, von dem aus gerechnet wird.</param>
    /// <returns>Eine Task mit den Jubiläen, nach Jahr und Eintrittsdatum sortiert; berücksichtigt werden aktive Mitglieder mit Eintrittsdatum und ohne Austrittsdatum.</returns>
    public async Task<List<JubilaeumDto>> Liste(DateTime heute)
    {
        var mitglieder = await db.Mitglieder.AsNoTracking()
            .Where(m => m.Eintrittsdatum != null && m.Austrittsdatum == null
                && m.Mitgliedsstatus.Wert == GeburtstagsService.StatusAktiv)
            .Select(m => new { m.Id, m.Vorname, m.Nachname, Eintritt = m.Eintrittsdatum!.Value })
            .ToListAsync();

        // Solange die Vereinsdaten noch nie angelegt wurden, gelten die Vorgabejahre der Entitaet.
        var jubilaeumsjahre = await db.Vereinsdaten.AsNoTracking().Select(v => v.Jubilaeumsjahre).SingleOrDefaultAsync()
            ?? new Fortissimo.Data.Entitaeten.Vereinsdaten().Jubilaeumsjahre;

        return (from jahr in new[] { heute.Year, heute.Year + 1 }
                from m in mitglieder
                let jahre = jahr - m.Eintritt.Year
                where jubilaeumsjahre.Contains(jahre)
                orderby jahr, m.Eintritt.Month, m.Eintritt.Day, m.Nachname, m.Vorname
                select new JubilaeumDto(m.Id, m.Vorname, m.Nachname, m.Eintritt, jahr, jahre)).ToList();
    }
}
