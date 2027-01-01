using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class TerminartKonfiguration : IEntityTypeConfiguration<Terminart>
{
    public void Configure(EntityTypeBuilder<Terminart> entity)
    {

        entity.HasKey(e => e.Id);

        entity.Property(e => e.Aktiv)
            .HasDefaultValue(true)
            .HasSentinel(true);
        entity.Property(e => e.FuerStatistik)
            .HasDefaultValue(true)
            .HasSentinel(true);
        entity.Property(e => e.Sortierung)
            .HasDefaultValue(0);

        // Restrict wie bei jedem anderen Fremdschluessel auf StammdatenWert: Eine geloeschte
        // Vortragsart darf die Terminart nicht mitreissen. Die Stammdatenwerte lassen sich
        // ohnehin nicht loeschen, nur abschalten (Migration StammdatenwerteNichtLoeschbar).
        entity.HasOne(d => d.Vortragsart).WithMany(p => p.TerminartVortragsart)
            .HasForeignKey(d => d.VortragsartId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
