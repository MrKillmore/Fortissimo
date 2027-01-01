using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class NachrichtZustellungKonfiguration : IEntityTypeConfiguration<NachrichtZustellung>
{
    public void Configure(EntityTypeBuilder<NachrichtZustellung> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.NachrichtId, "NachrichtZustellung_nachrichtId_idx");

        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);
        entity.Property(e => e.Status)
            .HasDefaultValue(ZustellStatus.OFFEN);
        entity.Property(e => e.VersuchtAm);

        entity.HasOne(d => d.Mitglied).WithMany(p => p.NachrichtZustellung)
            .HasForeignKey(d => d.MitgliedId)
            .OnDelete(DeleteBehavior.Restrict);

        // Cascade, aus demselben Grund wie beim `NachrichtEmpfaenger`: Das
        // Zustellprotokoll haelt fest, was mit DIESER Nachricht geschah - ohne sie ist es
        // gegenstandslos. Die Aufbewahrungsfrist gilt der Nachricht; das Protokoll ist
        // ihr Anhang, nicht ihr Ueberlebender (Befund D-1).
        entity.HasOne(d => d.Nachricht).WithMany(p => p.NachrichtZustellung)
            .HasForeignKey(d => d.NachrichtId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
