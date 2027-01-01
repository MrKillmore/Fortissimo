using Fortissimo.Data;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Zeitplan;

/// <summary>
/// Liefert die wirksamen Werte der Einstellungen eines Laufs: die Vorgabe aus dem Code, überlagert von dem,
/// was die Verwaltung eingestellt hat.
/// </summary>
/// <remarks>
/// Der Lauf wird über seinen Typ benannt und nicht über eine Registrierung nachgeschlagen: Ein Lauf liest
/// seine eigenen Einstellungen, und das muss auch dort gehen, wo der Zeitplan selbst nicht läuft.
/// </remarks>
/// <param name="db">Der Datenbankkontext.</param>
public sealed class LaufOptionen(FortissimoDbContext db)
{
    /// <summary>Liefert die wirksamen Werte aller Einstellungen eines Laufs.</summary>
    /// <typeparam name="T">Der Typ des Laufs.</typeparam>
    /// <returns>Eine Aufgabe, deren Ergebnis den wirksamen Wert je Kennung der Einstellung enthält.</returns>
    public async Task<IReadOnlyDictionary<string, int>> Werte<T>() where T : IZeitplanAufgabe
    {
        var lauf = T.Schluessel;
        var gespeichert = await db.Zeitplanoptionen.AsNoTracking().Where(o => o.Lauf == lauf).ToDictionaryAsync(o => o.Option, o => o.Wert);
        return T.Optionen.ToDictionary(o => o.Schluessel, o => gespeichert.GetValueOrDefault(o.Schluessel, o.Vorgabe));
    }
}
