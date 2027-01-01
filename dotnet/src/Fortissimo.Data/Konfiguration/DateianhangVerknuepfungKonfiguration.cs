using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class DateianhangVerknuepfungKonfiguration : IEntityTypeConfiguration<DateianhangVerknuepfung>
{
    public void Configure(EntityTypeBuilder<DateianhangVerknuepfung> entity)
    {

        entity.HasKey(e => e.Id);

        // Dieselbe Datei zweimal an denselben Datensatz zu haengen ist ein Bedienfehler,
        // kein Sonderfall.
        entity.HasIndex(e => new { e.DateianhangId, e.EntityType, e.EntityId },
            "DateianhangVerknuepfung_dateianhangId_entityType_entityId_key").IsUnique();

        // Der Filter "was haengt an diesem Datensatz" ist der haeufigste Zugriff ueberhaupt -
        // jede Anhaengeliste einer Bearbeiten-Seite stellt genau diese Frage.
        entity.HasIndex(e => new { e.EntityType, e.EntityId }, "DateianhangVerknuepfung_entityType_entityId_idx");


        // Cascade: Wer die Datei loescht, loescht ihre Verweise mit - sie haetten ohne sie
        // keinen Gegenstand mehr.
        entity.HasOne(d => d.Dateianhang).WithMany(p => p.Verknuepfungen)
            .HasForeignKey(d => d.DateianhangId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
