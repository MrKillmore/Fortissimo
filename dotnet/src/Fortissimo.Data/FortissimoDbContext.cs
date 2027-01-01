using System;
using System.Collections.Generic;
using Fortissimo.Data.Entitaeten;
using Fortissimo.Shared;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Data;

public partial class FortissimoDbContext : DbContext
{
    public FortissimoDbContext(DbContextOptions<FortissimoDbContext> options)
        : base(options)
    {
    }

    /// Prisma legt fuer eine einfache Fremdschluesselspalte keinen Index an - nur
    /// fuer explizit deklarierte `@@index`/`@unique`. EF Core wuerde per Konvention
    /// (ForeignKeyIndexConvention) fuer jeden Fremdschluessel zusaetzlich einen
    /// `IX_&lt;Tabelle&gt;_&lt;Spalte&gt;`-Index anlegen; das entfernt hier den
    /// Schema-Unterschied an der Wurzel statt ihn nachtraeglich wegzufiltern.
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Conventions.Remove(typeof(Microsoft.EntityFrameworkCore.Metadata.Conventions.ForeignKeyIndexConvention));
    }

    public virtual DbSet<Ausruestungsgegenstand> Ausruestungsgegenstaende { get; set; }

    public virtual DbSet<Dateianhang> Dateianhaenge { get; set; }

    public virtual DbSet<DateianhangVerknuepfung> DateianhangVerknuepfungen { get; set; }

    public virtual DbSet<Druckvorlage> Druckvorlagen { get; set; }

    public virtual DbSet<Einzelprobe> Einzelproben { get; set; }

    public virtual DbSet<Erziehungsberechtigung> Erziehungsberechtigungen { get; set; }

    public virtual DbSet<Instrumententyp> Instrumententypen { get; set; }

    public virtual DbSet<Instrumentenzuordnung> Instrumentenzuordnungen { get; set; }

    public virtual DbSet<Kunde> Kunden { get; set; }

    public virtual DbSet<Mitglied> Mitglieder { get; set; }

    public virtual DbSet<MitgliedAmt> MitgliedAemter { get; set; }

    public virtual DbSet<MitgliedProbenreihe> MitgliedProbenreihen { get; set; }

    public virtual DbSet<Musikstueck> Musikstuecke { get; set; }

    public virtual DbSet<Nachricht> Nachrichten { get; set; }

    public virtual DbSet<NachrichtEmpfaenger> NachrichtEmpfaenger { get; set; }

    public virtual DbSet<NachrichtZustellung> NachrichtZustellungen { get; set; }

    public virtual DbSet<PasswordResetToken> PasswordResetTokens { get; set; }

    public virtual DbSet<ProbenAnwesenheit> ProbenAnwesenheiten { get; set; }

    public virtual DbSet<Probenreihe> Probenreihen { get; set; }

    public virtual DbSet<Protokolleintrag> Protokolleintraege { get; set; }

    public virtual DbSet<PushAbo> PushAbos { get; set; }

    public virtual DbSet<Rechnung> Rechnungen { get; set; }

    public virtual DbSet<Spielauftrag> Spielauftraege { get; set; }

    public virtual DbSet<StammdatenKategorie> StammdatenKategorien { get; set; }

    public virtual DbSet<StammdatenWert> StammdatenWerte { get; set; }

    public virtual DbSet<Termin> Termine { get; set; }

    public virtual DbSet<TerminAnwesenheit> TerminAnwesenheiten { get; set; }

    public virtual DbSet<TerminMindestbesetzung> TerminMindestbesetzungen { get; set; }

    public virtual DbSet<TerminZusage> TerminZusagen { get; set; }

    public virtual DbSet<Terminart> Terminarten { get; set; }

    public virtual DbSet<TerminartMindestbesetzung> TerminartMindestbesetzungen { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<Vereinsdaten> Vereinsdaten { get; set; }

    public virtual DbSet<Zeitplaneinstellung> Zeitplaneinstellungen { get; set; }

    public virtual DbSet<Zeitplanoption> Zeitplanoptionen { get; set; }

    public virtual DbSet<ZusageErinnerung> ZusageErinnerungen { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasPostgresEnum("Dokumentart", new[] { "SPIELAUFTRAG", "RECHNUNG" })
            .HasPostgresEnum("EinzelprobeStatus", new[] { "STATTFINDEND", "AUSGEFALLEN" })
            .HasPostgresEnum("KundeStatus", new[] { "ERSTANFRAGE", "KUNDE" })
            .HasPostgresEnum("NachrichtKanal", new[] { "PUSH", "EMAIL" })
            .HasPostgresEnum("ProtokollBereich", new[] { "ANMELDUNG", "BENUTZER", "ERINNERUNGEN", "NACHRICHTEN", "MAIL", "PUSH", "SYSTEM" })
            .HasPostgresEnum("ProtokollStufe", new[] { "INFO", "WARNUNG", "FEHLER" })
            .HasPostgresEnum("RechnungStatus", new[] { "OFFEN", "BEZAHLT", "STORNIERT" })
            .HasPostgresEnum("Role", new[] { "ADMINISTRATOR", "VERWALTUNG", "MITGLIED", "ZUSCHAUER" })
            .HasPostgresEnum("SpielauftragStatus", new[] { "ERSTELLT", "VERSENDET", "UNTERSCHRIEBEN" })
            .HasPostgresEnum("TerminStatus", new[] { "ANGEFRAGT", "VERFUEGBARKEIT_WIRD_GEKLAERT", "BESTAETIGT", "DURCHGEFUEHRT", "STORNIERT", "ABGESCHLOSSEN" })
            .HasPostgresEnum("Zahlungsart", new[] { "BAR", "UEBERWEISUNG" })
            .HasPostgresEnum("ZusageStatus", new[] { "OFFEN", "ZUGESAGT", "ABGESAGT" })
            .HasPostgresEnum("ZustellStatus", new[] { "OFFEN", "GESENDET", "FEHLGESCHLAGEN", "KEINE_ADRESSE" });

        // Je Entitaet eine IEntityTypeConfiguration unter Konfiguration/ - vorher standen
        // alle 31 hier in einer Methode von rund 960 Zeilen.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FortissimoDbContext).Assembly);

        // NACH den Konfigurationen, nicht davor: Die Konvention laeuft ueber die
        // Eigenschaften des bereits aufgebauten Modells und wuerde sonst ein
        // unvollstaendiges vorfinden.
        Konventionen.Namenskonvention.Anwenden(modelBuilder);
        Konventionen.ZeitstempelKonvention.Anwenden(modelBuilder);
        modelBuilder.UseSerialColumns();

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
