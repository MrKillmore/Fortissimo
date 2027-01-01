using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class TerminartMindestbesetzungKonfiguration : IEntityTypeConfiguration<TerminartMindestbesetzung>
{
    public void Configure(EntityTypeBuilder<TerminartMindestbesetzung> entity)
    {

        entity.HasKey(e => e.Id);


        entity.HasOne(d => d.Instrumententyp).WithMany(p => p.TerminartMindestbesetzung)
            .HasForeignKey(d => d.InstrumententypId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Terminart).WithMany(p => p.TerminartMindestbesetzung)
            .HasForeignKey(d => d.TerminartId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
