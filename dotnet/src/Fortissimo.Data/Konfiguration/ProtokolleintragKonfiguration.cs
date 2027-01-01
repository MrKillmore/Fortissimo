using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class ProtokolleintragKonfiguration : IEntityTypeConfiguration<Protokolleintrag>
{
    public void Configure(EntityTypeBuilder<Protokolleintrag> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.Zeitpunkt, "Protokolleintrag_zeitpunkt_idx");

        entity.Property(e => e.Zeitpunkt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);

        entity.HasIndex(e => new { e.Stufe, e.Zeitpunkt }, "Protokolleintrag_stufe_zeitpunkt_idx");
    }
}
