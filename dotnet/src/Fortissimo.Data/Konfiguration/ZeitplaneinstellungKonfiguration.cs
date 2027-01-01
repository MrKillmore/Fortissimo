using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

/// <summary>
/// Konfiguriert die Tabelle der Überschreibungen zeitgesteuerter Läufe.
/// </summary>
internal sealed class ZeitplaneinstellungKonfiguration : IEntityTypeConfiguration<Zeitplaneinstellung>
{
    private const int SchluesselLaenge = 100;
    private const int MeldungLaenge = 1000;

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Zeitplaneinstellung> entity)
    {
        entity.HasKey(e => e.Schluessel);
        entity.Property(e => e.Schluessel).HasMaxLength(SchluesselLaenge);

        // Als Text statt als PostgreSQL-Enum: ein neuer Wert braucht dann keine eigene Migration
        // des Enum-Typs, und in der Tabelle steht lesbar "TAEGLICH".
        entity.Property(e => e.Haeufigkeit).HasConversion<string>();
        entity.Property(e => e.LetzteMeldung).HasMaxLength(MeldungLaenge);
    }
}
