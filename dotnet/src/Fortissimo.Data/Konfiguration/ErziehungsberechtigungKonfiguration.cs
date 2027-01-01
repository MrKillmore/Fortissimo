using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class ErziehungsberechtigungKonfiguration : IEntityTypeConfiguration<Erziehungsberechtigung>
{
    public void Configure(EntityTypeBuilder<Erziehungsberechtigung> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => new { e.KindId, e.ErziehungsberechtigterId }, "Erziehungsberechtigung_kindId_erziehungsberechtigterId_key").IsUnique();


        entity.HasOne(d => d.Erziehungsberechtigter).WithMany(p => p.ErziehungsberechtigungErziehungsberechtigter)
            .HasForeignKey(d => d.ErziehungsberechtigterId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Kind).WithMany(p => p.ErziehungsberechtigungKind)
            .HasForeignKey(d => d.KindId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
