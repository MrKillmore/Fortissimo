using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class TerminMindestbesetzungKonfiguration : IEntityTypeConfiguration<TerminMindestbesetzung>
{
    public void Configure(EntityTypeBuilder<TerminMindestbesetzung> entity)
    {

        entity.HasKey(e => e.Id);


        entity.HasOne(d => d.Instrumententyp).WithMany(p => p.TerminMindestbesetzung)
            .HasForeignKey(d => d.InstrumententypId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Termin).WithMany(p => p.TerminMindestbesetzung)
            .HasForeignKey(d => d.TerminId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
