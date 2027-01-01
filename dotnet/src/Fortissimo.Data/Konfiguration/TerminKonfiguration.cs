using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class TerminKonfiguration : IEntityTypeConfiguration<Termin>
{
    public void Configure(EntityTypeBuilder<Termin> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.AltId, "Termin_altId_key").IsUnique();

        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);
        entity.Property(e => e.Datum);
        entity.Property(e => e.ErinnerungVorTerminGesendetAm);
        entity.Property(e => e.OeffentlichSichtbar)
            .HasDefaultValue(false);
        entity.Property(e => e.Status)
            .HasDefaultValue(TerminStatus.ANGEFRAGT);
        entity.Property(e => e.ZusageAblaufdatum);

        entity.HasOne(d => d.Kunde).WithMany(p => p.Termin)
            .HasForeignKey(d => d.KundeId)
            .OnDelete(DeleteBehavior.SetNull);

        entity.HasOne(d => d.Terminart).WithMany(p => p.Termin)
            .HasForeignKey(d => d.TerminartId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
