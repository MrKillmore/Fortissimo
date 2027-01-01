using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class ProbenreiheKonfiguration : IEntityTypeConfiguration<Probenreihe>
{
    public void Configure(EntityTypeBuilder<Probenreihe> entity)
    {

        entity.HasKey(e => e.Id);

        entity.Property(e => e.Aktiv)
            .HasDefaultValue(true)
            .HasSentinel(true);
        entity.Property(e => e.Sortierung)
            .HasDefaultValue(0);
    }
}
