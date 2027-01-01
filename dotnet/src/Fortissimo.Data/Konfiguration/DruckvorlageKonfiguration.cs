using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class DruckvorlageKonfiguration : IEntityTypeConfiguration<Druckvorlage>
{
    public void Configure(EntityTypeBuilder<Druckvorlage> entity)
    {

        entity.HasKey(e => e.Id);


        entity.HasIndex(e => e.Dokumentart, "Druckvorlage_dokumentart_key").IsUnique();
    }
}
