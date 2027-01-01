using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class MitgliedKonfiguration : IEntityTypeConfiguration<Mitglied>
{
    public void Configure(EntityTypeBuilder<Mitglied> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.AltId, "Mitglied_altId_key").IsUnique();

        entity.HasIndex(e => e.Mitgliedsnummer, "Mitglied_mitgliedsnummer_key").IsUnique();

        entity.HasIndex(e => e.UserId, "Mitglied_userId_key").IsUnique();

        entity.Property(e => e.Austrittsdatum);
        entity.Property(e => e.BenachrichtigungPerEmail)
            .HasDefaultValue(true)
            .HasSentinel(true);
        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);
        entity.Property(e => e.Eintrittsdatum);
        entity.Property(e => e.Geburtsdatum);
        entity.Property(e => e.NimmtAnSpielterminenTeil)
            .HasDefaultValue(true)
            .HasSentinel(true);

        entity.HasOne(d => d.Anrede).WithMany(p => p.MitgliedAnrede)
            .HasForeignKey(d => d.AnredeId)
            // Restrict, nicht SetNull: Ein Stammdatenwert, der noch irgendwo haengt,
            // darf nicht geloescht werden (Entscheidung des Nutzers vom 2026-09-15).
            // SetNull haette die Spalte bei allen betroffenen Saetzen still geleert -
            // die Beziehung waere weg, ohne dass es jemand merkt. Abschalten ueber
            // `Aktiv` bleibt der Weg, einen Wert aus dem Angebot zu nehmen.
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Geschlecht).WithMany(p => p.MitgliedGeschlecht)
            .HasForeignKey(d => d.GeschlechtId)
            // Restrict, nicht SetNull: Ein Stammdatenwert, der noch irgendwo haengt,
            // darf nicht geloescht werden (Entscheidung des Nutzers vom 2026-09-15).
            // SetNull haette die Spalte bei allen betroffenen Saetzen still geleert -
            // die Beziehung waere weg, ohne dass es jemand merkt. Abschalten ueber
            // `Aktiv` bleibt der Weg, einen Wert aus dem Angebot zu nehmen.
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Hosengroesse).WithMany(p => p.MitgliedHosengroesse)
            .HasForeignKey(d => d.HosengroesseId)
            // Restrict, nicht SetNull: Ein Stammdatenwert, der noch irgendwo haengt,
            // darf nicht geloescht werden (Entscheidung des Nutzers vom 2026-09-15).
            // SetNull haette die Spalte bei allen betroffenen Saetzen still geleert -
            // die Beziehung waere weg, ohne dass es jemand merkt. Abschalten ueber
            // `Aktiv` bleibt der Weg, einen Wert aus dem Angebot zu nehmen.
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Jackengroesse).WithMany(p => p.MitgliedJackengroesse)
            .HasForeignKey(d => d.JackengroesseId)
            // Restrict, nicht SetNull: Ein Stammdatenwert, der noch irgendwo haengt,
            // darf nicht geloescht werden (Entscheidung des Nutzers vom 2026-09-15).
            // SetNull haette die Spalte bei allen betroffenen Saetzen still geleert -
            // die Beziehung waere weg, ohne dass es jemand merkt. Abschalten ueber
            // `Aktiv` bleibt der Weg, einen Wert aus dem Angebot zu nehmen.
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Mitgliedsstatus).WithMany(p => p.MitgliedMitgliedsstatus)
            .HasForeignKey(d => d.MitgliedsstatusId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.Register).WithMany(p => p.MitgliedRegister)
            .HasForeignKey(d => d.RegisterId)
            // Restrict, nicht SetNull: Ein Stammdatenwert, der noch irgendwo haengt,
            // darf nicht geloescht werden (Entscheidung des Nutzers vom 2026-09-15).
            // SetNull haette die Spalte bei allen betroffenen Saetzen still geleert -
            // die Beziehung waere weg, ohne dass es jemand merkt. Abschalten ueber
            // `Aktiv` bleibt der Weg, einen Wert aus dem Angebot zu nehmen.
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(d => d.User).WithOne(p => p.Mitglied)
            .HasForeignKey<Mitglied>(d => d.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
