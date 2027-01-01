using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fortissimo.Data.Konfiguration;

internal sealed class RechnungKonfiguration : IEntityTypeConfiguration<Rechnung>
{
    public void Configure(EntityTypeBuilder<Rechnung> entity)
    {

        entity.HasKey(e => e.Id);

        entity.HasIndex(e => e.TerminId, "Rechnung_terminId_key").IsUnique();

        // Eine Rechnungsnummer darf es nur einmal geben - das ist keine Ordnungsfrage,
        // sondern Vorgabe (§14 UStG). Der Index ist zugleich die letzte Sicherung gegen
        // zwei gleichzeitige Anlegevorgaenge: Die Nummer wird im Dienst aus dem Bestand
        // abgeleitet, und zwischen Lesen und Schreiben liegt ein Augenblick.
        entity.HasIndex(e => e.Rechnungsnummer, "Rechnung_rechnungsnummer_key").IsUnique();

        entity.Property(e => e.CreatedAt)
            .HasDefaultValueSql(Konventionen.ZeitstempelKonvention.JetztUtc);
        entity.Property(e => e.Status)
            .HasDefaultValue(RechnungStatus.OFFEN);
        entity.Property(e => e.VersendetAm);

        // Cascade, nicht SetNull: Je Termin gibt es hoechstens EINE Rechnung
        // (Rechnung_terminId_key). Mit SetNull blieb nach dem Loeschen der Datei ein
        // Datensatz ohne Anhang stehen, sein Status am Termin ebenso - und weil der Platz
        // besetzt war, liess sich nie wieder eine Rechnung erzeugen. Der Nutzer hat
        // genau das am 2026-09-17 gemeldet.
        //
        // Behoben wurde es damals im Dienst (RechnungenService/DateianhaengeService), und
        // das bleibt auch so - der Dienst raeumt zusaetzlich die Datei im Speicher weg,
        // das kann die Datenbank nicht. Diese Regel ist die Absicherung darunter: Jeder
        // ANDERE Weg zum Loeschen einer Datei - ein zweiter Dienst, ein Wartungsskript,
        // psql - haette die Luecke sonst wieder geoeffnet.
        entity.HasOne(d => d.Dateianhang).WithMany(p => p.Rechnung)
            .HasForeignKey(d => d.DateianhangId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasOne(d => d.Termin).WithOne(p => p.Rechnung)
            .HasForeignKey<Rechnung>(d => d.TerminId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
