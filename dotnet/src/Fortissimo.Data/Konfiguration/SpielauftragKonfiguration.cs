using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class SpielauftragKonfiguration : IEntityTypeConfiguration<Spielauftrag>
{
    public void Configure(EntityTypeBuilder<Spielauftrag> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.TerminId, "Spielauftrag_terminId_key").IsUnique();

        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);
        entity.Property(e => e.Status)
            .HasDefaultValue(SpielauftragStatus.ERSTELLT);
        entity.Property(e => e.VersendetAm);

        // Cascade, nicht SetNull: Je Termin gibt es hoechstens EINEN Spielauftrag
        // (Spielauftrag_terminId_key). Mit SetNull blieb nach dem Loeschen der Datei ein
        // Datensatz ohne Anhang stehen, sein Status am Termin ebenso - und weil der Platz
        // besetzt war, liess sich nie wieder ein Spielauftrag erzeugen. Der Nutzer hat
        // genau das am 2026-09-17 gemeldet.
        //
        // Behoben wurde es damals im Dienst (SpielauftraegeService/DateianhaengeService), und
        // das bleibt auch so - der Dienst raeumt zusaetzlich die Datei im Speicher weg,
        // das kann die Datenbank nicht. Diese Regel ist die Absicherung darunter: Jeder
        // ANDERE Weg zum Loeschen einer Datei - ein zweiter Dienst, ein Wartungsskript,
        // psql - haette die Luecke sonst wieder geoeffnet.
        entity.HasOne(d => d.Dateianhang).WithMany(p => p.Spielauftrag)
            .HasForeignKey(d => d.DateianhangId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne(d => d.Termin).WithOne(p => p.Spielauftrag)
            .HasForeignKey<Spielauftrag>(d => d.TerminId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
