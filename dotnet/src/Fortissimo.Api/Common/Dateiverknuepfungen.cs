using Fortissimo.Data;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Common;

/// Das Aufraeumen der Dateiverknuepfungen eines geloeschten Datensatzes - an einer Stelle.
///
/// `DateianhangVerknuepfung` ist polymorph: `EntityType` als Zeichenkette, `EntityId` als
/// blanker `int` **ohne Fremdschluessel** (die Begruendung steht an der Entitaet - EF kennt
/// wie Prisma keine echten polymorphen Beziehungen). Die Datenbank kann diesen Bezug also
/// nicht schuetzen; anders als bei allen anderen Loeschregeln muss es hier der Code tun.
///
/// Wer eine Datei an eine Rechnung gehaengt und die Rechnung geloescht hat, behielt bis
/// v3.1.34 eine Verknuepfungszeile, die auf nichts mehr zeigt (Befund D-3). Sichtbar war
/// sie danach nirgends - im freien Ablagebereich nicht, weil `Verknuepfungen.Count == 0`
/// nicht zutrifft, und im Dateireiter des Datensatzes nicht, weil es den Datensatz nicht
/// mehr gibt. Kein Datenverlust, aber ein halber Zustand.
///
/// Weil `serial` keine Ids wiederverwendet, konnte die Datei nie an einem fremden Datensatz
/// wieder auftauchen - deshalb ist es lange nicht aufgefallen.
public static class Dateiverknuepfungen
{
    /// Loest alle Verknuepfungen dieses Datensatzes. **Die Dateien selbst bleiben** - eine
    /// Datei ohne Verknuepfung liegt im freien Ablagebereich unter /dokumente, genau wie
    /// eine von Hand geloeste.
    ///
    /// Der `entityType` ist der **Klassenname der Entitaet** (`Rechnung`, `Einzelprobe`),
    /// genau wie in `DateianhaengeService.ErlaubteEntityTypes`. Deshalb genuegt
    /// `typeof(T).Name` und es braucht keinen zusaetzlichen Parameter an den Repositories.
    /// **Ueber den ChangeTracker, nicht mit `ExecuteDelete`.** Das ist hier kein Geschmack:
    /// `DateianhaengeService.Delete` laedt den Anhang samt seinen Verknuepfungen und
    /// entfernt sie ueber den Tracker. Waeren dieselben Zeilen vorher mit `ExecuteDelete`
    /// an ihm vorbei geloescht worden, traefe sein `SaveChanges` auf null Zeilen statt auf
    /// eine - `DbUpdateConcurrencyException`, mitten im Loeschen einer Rechnung. Genau das
    /// ist beim Bau dieser Methode passiert (drei Tests rot).
    ///
    /// Der Aufrufer speichert nicht selbst: Die Zeilen sind nur VORGEMERKT und verschwinden
    /// mit dem `SaveChanges`, das die Entitaet selbst loescht. Damit ist beides ein
    /// Befehlspaket und von sich aus unteilbar - es braucht keine Transaktionsklammer.
    public static async Task LoeseDateiverknuepfungen(this FortissimoDbContext db, string entityType, int entityId)
    {
        var verknuepfungen = await db.DateianhangVerknuepfungen
            .Where(v => v.EntityType == entityType && v.EntityId == entityId)
            .ToListAsync();
        db.DateianhangVerknuepfungen.RemoveRange(verknuepfungen);
    }
}
