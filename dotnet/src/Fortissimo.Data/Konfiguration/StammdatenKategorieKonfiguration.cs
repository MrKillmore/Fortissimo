using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class StammdatenKategorieKonfiguration : IEntityTypeConfiguration<StammdatenKategorie>
{
    public void Configure(EntityTypeBuilder<StammdatenKategorie> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.Key, "StammdatenKategorie_key_key").IsUnique();

    }
}
