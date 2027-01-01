using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class KundeKonfiguration : IEntityTypeConfiguration<Kunde>
{
    public void Configure(EntityTypeBuilder<Kunde> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.AltId, "Kunde_altId_key").IsUnique();

        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);
        entity.Property(e => e.Status)
            .HasDefaultValue(KundeStatus.ERSTANFRAGE);
    }
}
