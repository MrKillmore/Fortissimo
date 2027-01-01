using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class InstrumententypKonfiguration : IEntityTypeConfiguration<Instrumententyp>
{
    public void Configure(EntityTypeBuilder<Instrumententyp> entity)
    {

        entity.HasKey(e => e.Id);

        entity.Property(e => e.Aktiv)
            .HasDefaultValue(true)
            .HasSentinel(true);
        entity.Property(e => e.Sortierung)
            .HasDefaultValue(0);

        entity.HasMany(d => d.Vortragsart).WithMany(p => p.Instrumententyp)
            .UsingEntity<Dictionary<string, object>>(
                "InstrumententypVortragsart",
                r => r.HasOne<StammdatenWert>().WithMany()
                    .HasForeignKey("VortragsartId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .HasConstraintName("InstrumententypVortragsart_vortragsartId_fkey"),
                l => l.HasOne<Instrumententyp>().WithMany()
                    .HasForeignKey("InstrumententypId")
                    .OnDelete(DeleteBehavior.Restrict)
                    .HasConstraintName("InstrumententypVortragsart_instrumententypId_fkey"),
                j =>
                {
                    j.HasKey("InstrumententypId", "VortragsartId");
                    j.IndexerProperty<int>("InstrumententypId").HasColumnName("instrumententypId");
                    j.IndexerProperty<int>("VortragsartId").HasColumnName("vortragsartId");
                });
    }
}
