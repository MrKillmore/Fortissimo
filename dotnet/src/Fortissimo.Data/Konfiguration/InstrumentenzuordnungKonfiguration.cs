using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class InstrumentenzuordnungKonfiguration : IEntityTypeConfiguration<Instrumentenzuordnung>
{
    public void Configure(EntityTypeBuilder<Instrumentenzuordnung> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => new { e.MitgliedId, e.VortragsartId }, "Instrumentenzuordnung_mitgliedId_vortragsartId_key").IsUnique();


        entity.HasOne(d => d.Instrumententyp).WithMany(p => p.Instrumentenzuordnung)
            .HasForeignKey(d => d.InstrumententypId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Mitglied).WithMany(p => p.Instrumentenzuordnung)
            .HasForeignKey(d => d.MitgliedId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Vortragsart).WithMany(p => p.Instrumentenzuordnung)
            .HasForeignKey(d => d.VortragsartId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
