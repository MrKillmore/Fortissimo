using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class StammdatenWertKonfiguration : IEntityTypeConfiguration<StammdatenWert>
{
    public void Configure(EntityTypeBuilder<StammdatenWert> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => new { e.KategorieId, e.Wert }, "StammdatenWert_kategorieId_wert_key").IsUnique();

        entity.Property(e => e.Aktiv)
            .HasDefaultValue(true)
            .HasSentinel(true);
        entity.Property(e => e.Sortierung)
            .HasDefaultValue(0);

        entity.HasOne(d => d.Kategorie).WithMany(p => p.Werte)
            .HasForeignKey(d => d.KategorieId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
