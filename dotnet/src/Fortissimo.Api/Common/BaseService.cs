namespace Fortissimo.Api.Common;

/// Das Service-Grundgeruest ueber einem `GenericRepository`. Alle fuenf Operationen sind
/// `virtual`: Ein Modul, das vor dem Anlegen etwas pruefen muss (Terminarten pruefen ihre
/// Mindestbesetzung, Instrumententypen ihre Vortragsarten), ueberschreibt die eine Methode
/// und ruft `base` - statt das ganze Geruest aufzugeben.
///
/// Der Ablauf: die immer gleiche Abfolge aus
/// Laden, Nicht-gefunden-Pruefung und Abbildung auf das DTO. Die fachliche Arbeit - das
/// Mapping in beide Richtungen und die Teilaktualisierung - bleibt beim erbenden Service.
public abstract class BaseService<T, TDto, TCreateDto, TUpdateDto, TId>(GenericRepository<T, TId> repository)
    where T : class
{
    protected GenericRepository<T, TId> Repository { get; } = repository;

    /// Der fachliche Name der Entitaet fuer die Fehlermeldung ("Musikstueck", "Termin") -
    /// die 404-Meldungen lauten im ganzen Backend `"{Bezeichnung} {id} existiert nicht"`.
    protected abstract string Bezeichnung { get; }

    public virtual async Task<List<TDto>> FindAll() => (await Repository.FindAll()).Select(Zu).ToList();

    public virtual async Task<TDto> FindById(TId id) =>
        Zu(await Repository.FindById(id) ?? throw NichtGefunden(id));

    public virtual async Task<TDto> Create(TCreateDto dto) => Zu(await Repository.Create(Auf(dto)));

    /// Ein Datenbankzugriff, nicht zwei: das Repository meldet ueber null zurueck, dass es
    /// die Entitaet nicht gab - eine vorgeschaltete Existenzpruefung waere eine zweite
    /// Abfrage auf dieselbe Zeile.
    public virtual async Task<TDto> Update(TId id, TUpdateDto dto) =>
        Zu(await Repository.Update(id, e => Uebernehmen(e, dto)) ?? throw NichtGefunden(id));

    public virtual async Task Delete(TId id)
    {
        if (!await Repository.Delete(id)) throw NichtGefunden(id);
    }

    private HttpFehler NichtGefunden(TId id) =>
        HttpFehler.NichtGefunden($"{Bezeichnung} {id} existiert nicht");

    /// Entitaet zu DTO.
    protected abstract TDto Zu(T entity);

    /// Anlage-DTO zu neuer Entitaet. Bewusst ohne Standardimplementierung: ein Cast vom
    /// DTO auf die Entitaet waere zur Uebersetzungszeit unauffaellig und zur Laufzeit ein
    /// `InvalidCastException`.
    protected abstract T Auf(TCreateDto dto);

    /// Uebertraegt die gesetzten Felder des PATCH-DTO auf die Entitaet - eine Reihe
    /// `if (dto.X.Gesetzt) e.X = dto.X.Wert;`, in allen sechzehn Modulen gleich.
    ///
    /// Bis v3.1.31 verwies dieser Satz auf einen Helfer, den kein einziger Codepfad der
    /// Anwendung erreichte. Er ist geloescht: Die 137 Zuweisungen im Backend sind keine
    /// Wiederholung derselben ENTSCHEIDUNG, sondern 137 verschiedene Felder - das ist
    /// Fleiss, kein Duplikat, und `Anwenden(e, dto.Strasse, (x, w) => x.Strasse = w)` ist
    /// laenger und schwerer zu lesen als die if-Zeile, die er ersetzen sollte (Befund B1).
    protected abstract Task Uebernehmen(T entity, TUpdateDto dto);
}
