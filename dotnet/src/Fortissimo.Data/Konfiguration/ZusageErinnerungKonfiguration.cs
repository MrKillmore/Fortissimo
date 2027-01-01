using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class ZusageErinnerungKonfiguration : IEntityTypeConfiguration<ZusageErinnerung>
{
    public void Configure(EntityTypeBuilder<ZusageErinnerung> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.TerminZusageId, "ZusageErinnerung_terminZusageId_idx");

        entity.Property(e => e.GesendetAm)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);

        // Cascade: Die Erinnerung haelt nur fest, dass zu DIESER Zusage schon einmal
        // erinnert wurde, damit es nicht zweimal geschieht. Ohne die Zusage hat der Satz
        // keinen Gegenstand mehr - kein Datenverlust, sondern das Ende seines Zwecks.
        //
        // Restrict hat hier bereits einen Produktivfehler verursacht: Bis zum 2026-09-16
        // loeschte `ZusagenRepository.Delete` nur die Zusage. Das ging gut, solange noch
        // keine Erinnerung gelaufen war - und schlug fehl, sobald eine gelaufen WAR.
        // Produktiv laeuft die Automatik jede Nacht, also traf es so gut wie jede Zusage
        // eines anstehenden Termins: PostgreSQL 23503, daraus eine 500, und in der
        // Oberflaeche blieb der Dialog stumm stehen. Geflickt wurde es damals im
        // Repository, an ZWEI Stellen; seit v3.1.29 steht die Regel hier, wo sie fuer
        // jeden Loeschweg gilt (Befund D-1).
        entity.HasOne(d => d.TerminZusage).WithMany(p => p.ZusageErinnerung)
            .HasForeignKey(d => d.TerminZusageId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
