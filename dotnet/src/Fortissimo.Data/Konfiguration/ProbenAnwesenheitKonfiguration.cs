using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class ProbenAnwesenheitKonfiguration : IEntityTypeConfiguration<ProbenAnwesenheit>
{
    public void Configure(EntityTypeBuilder<ProbenAnwesenheit> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => new { e.EinzelprobeId, e.MitgliedId }, "ProbenAnwesenheit_einzelprobeId_mitgliedId_key").IsUnique();


        // Cascade: Eine Anwesenheitszeile OHNE ihre Probe hat keinen Gegenstand mehr -
        // "wer war am 14. da" ist ohne den 14. keine Aussage. Das Repository raeumte sie
        // bis v3.1.29 von Hand weg (EinzelprobenRepository.Delete), weil Restrict das
        // Loeschen der Probe sonst mit einem Fremdschluesselfehler abwies. Dieselbe Regel,
        // nur jetzt dort, wo sie hingehoert (Befund D-1).
        //
        // Beim Mitglied bleibt es bei Restrict, und das ist kein Versehen: Die Anwesenheit
        // ist Teil der Probengeschichte. Ein Mitglied, an dem noch Anwesenheiten haengen,
        // soll sich nicht loeschen lassen - es wird auf inaktiv gesetzt.
        entity.HasOne(d => d.Einzelprobe).WithMany(p => p.ProbenAnwesenheit)
            .HasForeignKey(d => d.EinzelprobeId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne(d => d.Mitglied).WithMany(p => p.ProbenAnwesenheit)
            .HasForeignKey(d => d.MitgliedId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
