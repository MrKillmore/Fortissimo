using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class NachrichtKonfiguration : IEntityTypeConfiguration<Nachricht>
{
    public void Configure(EntityTypeBuilder<Nachricht> entity)
    {

        entity.HasKey(e => e.Id);

        entity.Property(e => e.Kanaele).HasColumnName("kanaele").IsRequired(false);
        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);
        entity.Property(e => e.ZustellungBeendetAm);
        entity.Property(e => e.ZustellungGestartetAm);

        entity.HasOne(d => d.ErstelltVonUser).WithMany(p => p.Nachricht)
            .HasForeignKey(d => d.ErstelltVonUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
