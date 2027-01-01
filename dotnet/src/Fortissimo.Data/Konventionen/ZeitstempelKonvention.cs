using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Fortissimo.Data.Konventionen;

/// Prisma speichert UTC in `timestamp(3) without time zone`. Npgsql wirft bei
/// Kind=Utc auf diesem Spaltentyp; deshalb beim Schreiben Unspecified, beim
/// Lesen Utc setzen.
public static class ZeitstempelKonvention
{
    public static readonly ValueConverter<DateTime, DateTime> Konverter = new(
        v => DateTime.SpecifyKind(v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v, DateTimeKind.Unspecified),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    public static readonly ValueConverter<DateTime?, DateTime?> KonverterNullable = new(
        v => v.HasValue ? DateTime.SpecifyKind(v.Value.Kind == DateTimeKind.Local ? v.Value.ToUniversalTime() : v.Value, DateTimeKind.Unspecified) : null,
        v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : null);

    /// Der Spaltentyp, ohne den der Konverter oben falsch waere. Er stand bis v3.1.36
    /// **33-mal von Hand** in den Konfigurationen - Datei fuer Datei deckungsgleich mit den
    /// 33 `DateTime`-Eigenschaften der Entitaeten, also lueckenlos, aber nur durch Fleiss
    /// (Befund D-4).
    ///
    /// Was fehlte, war der Halt: Wird eines Tages eine `DateTime`-Eigenschaft ohne diese
    /// Zeile ergaenzt, mappt Npgsql sie auf `timestamptz`, der Konverter schreibt
    /// `Unspecified` hinein - und der Wert verschiebt sich still, ohne Fehlermeldung. Genau
    /// die Falle, die der Kommentar oben beschreibt.
    ///
    /// Die Konvention laeuft ohnehin ueber dieselben Eigenschaften; sie setzt den Typ jetzt
    /// gleich mit.
    public const string Spaltentyp = "timestamp(3) without time zone";

    /// Der Datenbank-Default fuer `createdAt` - **festgenagelt auf UTC**, nicht
    /// `CURRENT_TIMESTAMP`.
    ///
    /// Beide liefern heute dasselbe, aber nur, WEIL der Postgres-Container keine `TZ`
    /// gesetzt bekommt. `TZ: Europe/Berlin` steht in der Compose-Datei beim **backend**,
    /// mit gutem Grund und Kommentar; der `db`-Dienst darueber hat keine. Bekaeme er eine,
    /// schnitte `CURRENT_TIMESTAMP` beim Cast nach `timestamp without time zone` kuenftig
    /// in Berliner Ortszeit ab - sechzehn Felder wanderten um zwei Stunden, die drei, die
    /// ihren Wert im Dienst setzen (`DateTime.UtcNow`), blieben, und nirgends gaebe es eine
    /// Fehlermeldung (Befund D-5).
    ///
    /// Mit `timezone('utc', now())` ist die Sitzungszeitzone gleichgueltig.
    public const string JetztUtc = "timezone('utc', now())";

    /// Laeuft NACH den Konfigurationen (siehe `FortissimoDbContext.OnModelCreating`), setzt
    /// also auf ein fertiges Modell. `SetColumnType` ueberschreibt dabei die 33
    /// handgeschriebenen Angaben mit demselben Wert - das Modell bleibt identisch, belegt
    /// mit einer leeren Probemigration.
    public static void Anwenden(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            foreach (var p in entity.GetProperties())
            {
                if (p.ClrType == typeof(DateTime)) p.SetValueConverter(Konverter);
                else if (p.ClrType == typeof(DateTime?)) p.SetValueConverter(KonverterNullable);
                else continue;

                p.SetColumnType(Spaltentyp);
            }
    }
}
