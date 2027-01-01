namespace Fortissimo.Data.Entitaeten;

/// Woran eine Datei haengt. Seit v3.1.0 eine eigene Tabelle statt zweier Spalten am
/// Dateianhang: **Dieselbe Datei kann an mehreren Datensaetzen haengen** - eine Rechnung
/// beim Kunden UND am Termin, ein Probenplan an der Probenreihe UND an der Einzelprobe
/// (Entscheidung des Nutzers vom 2026-09-15).
///
/// `EntityType` ist eine Zeichenkette, kein Fremdschluessel: EF kennt - wie Prisma zuvor -
/// keine echten polymorphen Relationen. Geprueft wird sie gegen
/// `DateianhaengeService.ErlaubteEntityTypes`. **"Dateianhang" steht dort bewusst nicht**:
/// Eine Datei an eine Datei zu haengen ergaebe keinen Sinn und liesse Kreise zu.
///
/// Keine Verknuepfung heisst "freier Ablagebereich" - der Satz, der frueher "entityType und
/// entityId sind beide null" hiess.
public partial class DateianhangVerknuepfung
{
    public int Id { get; set; }

    public int DateianhangId { get; set; }

    public string EntityType { get; set; } = null!;

    public int EntityId { get; set; }

    public virtual Dateianhang Dateianhang { get; set; } = null!;
}
