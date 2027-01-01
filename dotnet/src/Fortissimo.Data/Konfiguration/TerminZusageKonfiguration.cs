using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class TerminZusageKonfiguration : IEntityTypeConfiguration<TerminZusage>
{
    public void Configure(EntityTypeBuilder<TerminZusage> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => new { e.TerminId, e.MitgliedId }, "TerminZusage_terminId_mitgliedId_key").IsUnique();

        entity.HasIndex(e => e.Uuid, "TerminZusage_uuid_key").IsUnique();

        entity.Property(e => e.Status)
            .HasDefaultValue(ZusageStatus.OFFEN);

        entity.HasOne(d => d.Mitglied).WithMany(p => p.TerminZusage)
            .HasForeignKey(d => d.MitgliedId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Termin).WithMany(p => p.TerminZusage)
            .HasForeignKey(d => d.TerminId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
