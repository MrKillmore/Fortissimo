using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class NachrichtEmpfaengerKonfiguration : IEntityTypeConfiguration<NachrichtEmpfaenger>
{
    public void Configure(EntityTypeBuilder<NachrichtEmpfaenger> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => new { e.NachrichtId, e.MitgliedId }, "NachrichtEmpfaenger_nachrichtId_mitgliedId_key").IsUnique();


        entity.HasOne(d => d.Mitglied).WithMany(p => p.NachrichtEmpfaenger)
            .HasForeignKey(d => d.MitgliedId)
            .OnDelete(DeleteBehavior.Restrict);

        // Cascade: Die Empfaengerzeile sagt, an wen DIESE Nachricht ging. Ohne die
        // Nachricht hat sie keinen Gegenstand mehr. Bis v3.1.29 raeumte
        // `NachrichtenRepository.LoescheAelterAls` sie von Hand weg, weil Restrict das
        // Loeschen der Nachricht sonst abwies (Befund D-1).
        //
        // Der Verweis aufs Mitglied bleibt Restrict: Ein Mitglied, an dem noch Post
        // haengt, soll sich nicht loeschen lassen.
        entity.HasOne(d => d.Nachricht).WithMany(p => p.NachrichtEmpfaenger)
            .HasForeignKey(d => d.NachrichtId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
