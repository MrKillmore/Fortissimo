using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class MitgliedProbenreiheKonfiguration : IEntityTypeConfiguration<MitgliedProbenreihe>
{
    public void Configure(EntityTypeBuilder<MitgliedProbenreihe> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => new { e.MitgliedId, e.ProbenreiheId }, "MitgliedProbenreihe_mitgliedId_probenreiheId_key").IsUnique();


        // Cascade beim Mitglied, Restrict bei der Reihe: Eine Probenreihe mit Teilnehmern
        // bleibt loeschgeschuetzt - sonst verschwaende ein Klick die Anwesenheitshistorie
        // der Einzelproben.
        entity.HasOne(d => d.Mitglied).WithMany(p => p.MitgliedProbenreihe)
            .HasForeignKey(d => d.MitgliedId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne(d => d.Probenreihe).WithMany(p => p.MitgliedProbenreihe)
            .HasForeignKey(d => d.ProbenreiheId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
