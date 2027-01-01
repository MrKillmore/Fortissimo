using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class VereinsdatenKonfiguration : IEntityTypeConfiguration<Vereinsdaten>
{
    public void Configure(EntityTypeBuilder<Vereinsdaten> entity)
    {

        entity.HasKey(e => e.Id);

        // Die Singleton-Zusage steht seit v3.1.36 in der DATENBANK, nicht nur im Kommentar
        // darunter: Ohne sie verhinderte nichts eine zweite Zeile, und ab der zweiten
        // faellt `SingleAsync` im Dienst mit einer 500 um - genau die Gattung Befund, um
        // die es in diesem Review geht (D-10). Rein additiv; der Bestand hat eine Zeile
        // mit id = 1.
        entity.ToTable(t => t.HasCheckConstraint("Vereinsdaten_nur_eine_zeile", "\"id\" = 1"));

        // Singleton-Tabelle: die Anwendung setzt die Id immer selbst auf 1.
        // ValueGeneratedNever verhindert, dass EF den Wert je nach Sentinel-Vergleich
        // stillschweigend weglaesst - der DB-Default bleibt nur fuer Werkzeuge
        // ausserhalb von EF (z.B. rohe SQL-Inserts) erhalten.
        entity.Property(e => e.Id)
            .HasDefaultValue(1)
            .ValueGeneratedNever();
        entity.Property(e => e.AktualisiertAm);
        entity.Property(e => e.Kleinunternehmer)
            .HasDefaultValue(false);
        entity.Property(e => e.UmsatzsteuerProzent)
            .HasDefaultValue(7)
            .HasSentinel(7);

        // Der Standardwert steht in der Datenbank, damit die vorhandene Zeile beim Ausrollen
        // die bisherigen Jahre bekommt.
        entity.Property(e => e.Jubilaeumsjahre)
            .HasDefaultValueSql("'{5,10,25,50}'::integer[]");

        entity.HasOne(d => d.LogoDateianhang).WithMany(p => p.Vereinsdaten)
            .HasForeignKey(d => d.LogoDateianhangId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
