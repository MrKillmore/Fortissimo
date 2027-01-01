using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

/// <summary>
/// Konfiguriert die Tabelle der gewählten Werte für die Einstellungen zeitgesteuerter Läufe.
/// </summary>
internal sealed class ZeitplanoptionKonfiguration : IEntityTypeConfiguration<Zeitplanoption>
{
    /// <summary>Die größte Länge der Kennungen von Lauf und Option.</summary>
    private const int KennungLaenge = 100;

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Zeitplanoption> entity)
    {
        entity.HasKey(e => new { e.Lauf, e.Option });
        entity.Property(e => e.Lauf).HasMaxLength(KennungLaenge);
        entity.Property(e => e.Option).HasMaxLength(KennungLaenge);
    }
}
