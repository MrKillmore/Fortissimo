using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class TerminAnwesenheitKonfiguration : IEntityTypeConfiguration<TerminAnwesenheit>
{
    public void Configure(EntityTypeBuilder<TerminAnwesenheit> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => new { e.TerminId, e.MitgliedId }, "TerminAnwesenheit_terminId_mitgliedId_key").IsUnique();


        entity.HasOne(d => d.Mitglied).WithMany(p => p.TerminAnwesenheit)
            .HasForeignKey(d => d.MitgliedId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Termin).WithMany(p => p.TerminAnwesenheit)
            .HasForeignKey(d => d.TerminId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
