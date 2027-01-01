using Fortissimo.Data;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Common;

/// Die CRUD-Grundoperationen, die jedes fachliche Repository sonst gleichlautend selbst
/// schreibt. Die erbenden Repositories behalten ihre domaenenspezifischen Abfragen und
/// greifen dafuer ueber `GetDbSet()` auf ihre Tabelle zu.
///
/// Der Schluessel wird ueber `FindAsync` gesucht statt ueber einen selbstgebauten
/// Vergleichsausdruck: EF kennt die Schluesselspalte aus dem Modell, deshalb braucht es
/// hier weder einen `Id`-Zwang an `T` noch einen Ausdruck, den der Anbieter erst nach SQL
/// uebersetzen muesste.
public class GenericRepository<T, TId>(FortissimoDbContext db) where T : class
{
    protected FortissimoDbContext Db { get; } = db;

    /// Die Abfrage hinter `FindAll`. Hier haengen die Include-Ketten und die
    /// Standardsortierung eines erbenden Repositories - ohne diese Stelle verloere ein
    /// Modul mit Unterlisten sie beim Umstieg auf dieses Grundgeruest.
    protected virtual IQueryable<T> Abfrage() => Db.Set<T>();

    /// Das Laden einer einzelnen Zeile fuer `FindById`, `Update` und `Delete`. Ueber
    /// `FindAsync`, weil EF die Schluesselspalte aus dem Modell kennt; ein Repository, das
    /// hier Unterlisten mitladen muss, ueberschreibt die Methode mit einer eigenen Abfrage.
    protected virtual Task<T?> Laden(TId id) => Db.Set<T>().FindAsync(id).AsTask();

    /// Alle Entitaeten, ungetrackt - reiner Lesezugriff.
    public Task<List<T>> FindAll() => Abfrage().AsNoTracking().ToListAsync();

    /// Eine Entitaet nach Schluessel, getrackt - wie in den fachlichen Repositories auch,
    /// damit der Aufrufer sie unmittelbar aendern kann. Null, wenn es sie nicht gibt.
    public Task<T?> FindById(TId id) => Laden(id);

    /// Legt eine Entitaet an und speichert sie.
    public async Task<T> Create(T entity)
    {
        Db.Set<T>().Add(entity);
        await Db.SaveChangesAsync();
        return entity;
    }

    /// Wendet `aenderung` auf die Entitaet mit diesem Schluessel an und speichert.
    /// Null, wenn es sie nicht gibt - ob das ein 404 ist, entscheidet der Service,
    /// nicht das Repository.
    public async Task<T?> Update(TId id, Func<T, Task> aenderung)
    {
        var entity = await Laden(id);
        if (entity is null) return null;
        await aenderung(entity);
        await Db.SaveChangesAsync();
        return entity;
    }

    /// Loescht die Entitaet mit diesem Schluessel. False, wenn es sie nicht gab.
    ///
    /// Dabei gehen die **Dateiverknuepfungen** dieses Datensatzes mit - die Dateien selbst
    /// bleiben und liegen danach im freien Ablagebereich. Die Datenbank kann das nicht
    /// uebernehmen: `DateianhangVerknuepfung` ist polymorph und hat auf diesen Bezug keinen
    /// Fremdschluessel (Befund D-3, Begruendung in `Dateiverknuepfungen`).
    ///
    /// `typeof(T).Name` IST der `EntityType` - die Aufzaehlung in
    /// `DateianhaengeService.ErlaubteEntityTypes` besteht aus genau diesen Klassennamen.
    /// Sechs der zwoelf anhangfaehigen Entitaeten loeschen ueber dieses Grundgeruest; die
    /// drei uebrigen mit Loeschendpunkt (Einzelprobe, Rechnung, Spielauftrag) rufen
    /// dieselbe Methode selbst auf, und die restlichen drei (Mitglied, Termin,
    /// Vereinsdaten) haben gar keinen.
    ///
    /// Beides in EINEM `SaveChangesAsync`, deshalb ohne Transaktionsklammer: Ein
    /// Befehlspaket ist von sich aus unteilbar. Scheitert das Loeschen der Entitaet an
    /// einem Fremdschluessel, bleiben auch die Verknuepfungen stehen - die Datei laege
    /// sonst ohne Grund im freien Bereich, waehrend ihr Datensatz noch da ist.
    public async Task<bool> Delete(TId id)
    {
        var entity = await Laden(id);
        if (entity is null) return false;

        if (id is int ganzzahl) await Db.LoeseDateiverknuepfungen(typeof(T).Name, ganzzahl);
        Db.Set<T>().Remove(entity);
        await Db.SaveChangesAsync();
        return true;
    }

    /// Die Tabelle dieser Entitaet - fuer die eigenen Abfragen der erbenden Repositories.
    protected DbSet<T> GetDbSet() => Db.Set<T>();
}
