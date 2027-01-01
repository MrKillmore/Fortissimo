using Fortissimo.Data.Entitaeten;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class MitgliedAmtKonfiguration : IEntityTypeConfiguration<MitgliedAmt>
{
    public void Configure(EntityTypeBuilder<MitgliedAmt> entity)
    {

        entity.HasKey(e => e.Id);

        // Ein Amt steht bei einem Mitglied genau einmal - zweimal "Kassenwart" an derselben
        // Person ist ein Bedienfehler, kein Sonderfall.
        entity.HasIndex(e => new { e.MitgliedId, e.AmtId }, "MitgliedAmt_mitgliedId_amtId_key").IsUnique();


        // Cascade beim Mitglied, Restrict beim Amt: Wer ein Mitglied loescht, nimmt seine
        // Aemter mit; ein Amt, das noch jemand bekleidet, laesst sich dagegen nicht aus den
        // Stammdaten entfernen - es wird stillgelegt (Aktiv=false), wie bei jedem anderen
        // Stammdatenwert.
        entity.HasOne(d => d.Mitglied).WithMany(p => p.MitgliedAmt)
            .HasForeignKey(d => d.MitgliedId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne(d => d.Amt).WithMany(p => p.MitgliedAmt)
            .HasForeignKey(d => d.AmtId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
