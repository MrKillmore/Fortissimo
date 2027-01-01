using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class MusikstueckKonfiguration : IEntityTypeConfiguration<Musikstueck>
{
    public void Configure(EntityTypeBuilder<Musikstueck> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.AltId, "Musikstueck_altId_key").IsUnique();

        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);
        entity.Property(e => e.Repertoire)
            .HasDefaultValue(false);

        entity.HasOne(d => d.Genre).WithMany(p => p.MusikstueckGenre)
            .HasForeignKey(d => d.GenreId)
            // Restrict, nicht SetNull: Ein Stammdatenwert, der noch irgendwo haengt,
            // darf nicht geloescht werden (Entscheidung des Nutzers vom 2026-09-15).
            // SetNull haette die Spalte bei allen betroffenen Saetzen still geleert -
            // die Beziehung waere weg, ohne dass es jemand merkt. Abschalten ueber
            // `Aktiv` bleibt der Weg, einen Wert aus dem Angebot zu nehmen.
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Vortragsart).WithMany(p => p.MusikstueckVortragsart)
            .HasForeignKey(d => d.VortragsartId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
