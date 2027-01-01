using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class AusruestungsgegenstandKonfiguration : IEntityTypeConfiguration<Ausruestungsgegenstand>
{
    public void Configure(EntityTypeBuilder<Ausruestungsgegenstand> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.Inventarnummer, "Ausruestungsgegenstand_inventarnummer_key").IsUnique();

        entity.Property(e => e.Anschaffungsdatum);
        entity.Property(e => e.Ausgabedatum);
        entity.Property(e => e.Ausgemustert)
            .HasDefaultValue(false);
        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);
        entity.HasIndex(e => e.AltId, "Ausruestungsgegenstand_altId_key").IsUnique();


        entity.HasOne(d => d.AusgegebenAnMitglied).WithMany(p => p.Ausruestungsgegenstand)
            .HasForeignKey(d => d.AusgegebenAnMitgliedId)
            .OnDelete(DeleteBehavior.SetNull);

        entity.HasOne(d => d.Ausruestungstyp).WithMany(p => p.Ausruestungsgegenstand)
            .HasForeignKey(d => d.AusruestungstypId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Instrumententyp).WithMany(p => p.Ausruestungsgegenstand)
            .HasForeignKey(d => d.InstrumententypId)
            // Restrict wie die vier uebrigen Verweise auf Instrumententyp: Die Tabelle ist
            // eine Nachschlagetabelle wie StammdatenWert, und ein Typ, der noch an einem
            // Gegenstand haengt, darf nicht geloescht werden.
            .OnDelete(DeleteBehavior.Restrict);
    }
}
