using Fortissimo.Api.Common;
using Fortissimo.Api.Vereinsdaten;
using Fortissimo.Data;
using Fortissimo.Shared.Optionen;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Optionen;

/// <summary>Provides reading and changing the options of this installation.</summary>
/// <param name="db">The database context.</param>
/// <param name="vereinsdaten">The service that creates the single settings row if it is missing.</param>
public sealed class OptionenService(FortissimoDbContext db, VereinsdatenService vereinsdaten)
{
    /// <summary>Returns the options.</summary>
    /// <returns>A task that represents the asynchronous operation. The task result contains the options.</returns>
    public async Task<OptionenDto> Lade()
    {
        await vereinsdaten.Lade();
        var jahre = await db.Vereinsdaten.AsNoTracking().Select(v => v.Jubilaeumsjahre).SingleAsync();
        return new OptionenDto([.. jahre]);
    }

    /// <summary>Changes the options.</summary>
    /// <param name="dto">The new values.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the saved options.</returns>
    /// <exception cref="HttpFehler">The years are missing or break <see cref="Jubilaeumsregel"/>.</exception>
    public async Task<OptionenDto> Speichere(UpdateOptionenDto dto)
    {
        if (dto.Jubilaeumsjahre is not { } jahre) throw HttpFehler.Ungueltig("Die Jubiläumsjahre fehlen.");
        if (Jubilaeumsregel.Fehler(jahre) is { } fehler) throw HttpFehler.Ungueltig(fehler);

        await vereinsdaten.Lade();
        var zeile = await db.Vereinsdaten.SingleAsync();
        zeile.Jubilaeumsjahre = [.. jahre.Order()];
        zeile.AktualisiertAm = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return new OptionenDto([.. zeile.Jubilaeumsjahre]);
    }
}
