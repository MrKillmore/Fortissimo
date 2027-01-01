using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class EinzelprobeKonfiguration : IEntityTypeConfiguration<Einzelprobe>
{
    public void Configure(EntityTypeBuilder<Einzelprobe> entity)
    {

        entity.HasKey(e => e.Id);

        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);
        entity.Property(e => e.Datum);
        entity.Property(e => e.Status)
            .HasDefaultValue(EinzelprobeStatus.STATTFINDEND);

        entity.HasOne(d => d.Probenreihe).WithMany(p => p.Einzelprobe)
            .HasForeignKey(d => d.ProbenreiheId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
