using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Data.Konventionen;

/// Die Namensregeln der Datenbank - **einmal hingeschrieben statt 324-mal abgeschrieben**.
///
/// Gemessen vor diesem Umbau (Befund D-6): 264 `Property`-Ketten, davon **264 mit
/// `HasColumnName`** und **null**, deren Spaltenname von `camelCase(Eigenschaftsname)`
/// abwich. 34 `ToTable`, alle gleich dem Klassennamen. 35 Primaerschluessel, alle
/// `&lt;Tabelle&gt;_pkey`. 54 Fremdschluessel, alle `&lt;Tabelle&gt;_&lt;spalte&gt;_fkey`.
/// Die Gleichfoermigkeit war also lueckenlos - nur stand die Regel 324-mal da statt einmal,
/// und **203 dieser Ketten trugen ausser dem Spaltennamen gar nichts**.
///
/// Was in den Konfigurationen bleibt, ist genau das Interessante: Indizes, Vorgabewerte,
/// Beziehungen und ihre Loeschentscheidungen.
///
/// **Dass die Spalten `camelCase` heissen, ist die begruendete Prisma-Altlast** - hier geht
/// es nicht um die Benennung, sondern darum, wo sie steht.
///
/// Diese Konvention laeuft NACH `ApplyConfigurationsFromAssembly` (siehe die Begruendung
/// der Reihenfolge in `FortissimoDbContext.OnModelCreating`) und setzt die Namen deshalb
/// auf ein fertiges Modell. Eine abweichende Ableitung erzeugte ein `RENAME COLUMN` auf
/// Produktivdaten - der Beweis, dass keine abweicht, ist eine leere Probemigration und
/// steht VOR dem Commit, nicht danach.
public static class Namenskonvention
{
    public static void Anwenden(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            // Der Tabellenname kommt aus der Klasse - AUSSER bei Verknuepfungstabellen
            // ohne eigene Klasse: EF baut sie als "shared type entity" mit
            // `Dictionary<string, object>` als ClrType, und `ClrType.Name` waere dort
            // buchstaeblich "Dictionary`2". Der erste Probelauf dieser Konvention hat genau
            // das erzeugt - ein RENAME TABLE auf `InstrumententypVortragsart`. Genau dafuer
            // ist die Probemigration da.
            //
            // Ihre Schluessel- und Spaltennamen folgen aber derselben Regel wie ueberall,
            // und die Konvention setzt sie deshalb mit: Nur `continue` haette sie ohne Namen
            // gelassen, und EF haette aus `InstrumententypVortragsart_pkey` still ein
            // `PK_InstrumententypVortragsart` gemacht (zweiter Probelauf).
            if (!entity.HasSharedClrType) entity.SetTableName(entity.ClrType.Name);

            var tabelle = entity.GetTableName()!;

            foreach (var p in entity.GetProperties())
                p.SetColumnName(Klein(p.Name));

            foreach (var schluessel in entity.GetKeys().Where(k => k.IsPrimaryKey()))
                schluessel.SetName($"{tabelle}_pkey");

            foreach (var fremdschluessel in entity.GetForeignKeys())
            {
                // Nur einspaltige: Zusammengesetzte gibt es hier nicht, und eine Regel fuer
                // einen Fall, den es nicht gibt, waere geraten statt gemessen.
                if (fremdschluessel.Properties.Count != 1) continue;
                var spalte = Klein(fremdschluessel.Properties[0].Name);
                fremdschluessel.SetConstraintName($"{tabelle}_{spalte}_fkey");
            }
        }
    }

    /// `camelCase`: nur der erste Buchstabe faellt. `DateianhangId` wird `dateianhangId`,
    /// nicht `dateianhang_id` - die Spalten stammen aus Prisma und heissen so.
    private static string Klein(string name) =>
        name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];
}
