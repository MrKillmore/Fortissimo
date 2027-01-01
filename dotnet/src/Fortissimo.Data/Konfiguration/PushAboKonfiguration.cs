using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class PushAboKonfiguration : IEntityTypeConfiguration<PushAbo>
{
    public void Configure(EntityTypeBuilder<PushAbo> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.Endpoint, "PushAbo_endpoint_key").IsUnique();

        entity.HasIndex(e => e.UserId, "PushAbo_userId_idx");

        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);

        // Cascade AUSGESCHRIEBEN, obwohl EF fuer einen Pflicht-Fremdschluessel ohnehin
        // Cascade annimmt: Das war bis v3.1.36 die einzige der 53 Beziehungen ohne
        // ausdrueckliches `OnDelete` (Befund D-7). Sie war dabei richtig - aber durch das
        // zufaellige Zusammentreffen zweier Vorgaben, nicht durch eine Entscheidung.
        //
        // Wuerde `UserId` eines Tages nullbar, kippte der EF-Default wortlos auf
        // `ClientSetNull`. Und `UsersRepository.Delete` arbeitet mit `ExecuteDelete`, geht
        // also an EF-seitigen Kaskaden vorbei - gerettet haette nur die Regel in der
        // Datenbank, und genau die haette dann nicht mehr dort gestanden.
        //
        // Fachlich: Ein Push-Abo ist die Anmeldung EINES Geraets fuer EINEN Benutzer. Ohne
        // den Benutzer hat es keinen Gegenstand - dieselbe Ueberlegung wie bei den vier
        // Kaskaden aus v3.1.29.
        entity.HasOne(d => d.User).WithMany(p => p.PushAbo)
            .HasForeignKey(d => d.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
