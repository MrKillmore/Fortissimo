using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class Mitglied
{
    public int Id { get; set; }

    public string? Mitgliedsnummer { get; set; }

    public int? AnredeId { get; set; }

    public string Vorname { get; set; } = null!;

    public string Nachname { get; set; } = null!;

    public int? GeschlechtId { get; set; }

    public DateTime? Geburtsdatum { get; set; }

    public string? Strasse { get; set; }

    public string? Plz { get; set; }

    public string? Ort { get; set; }

    public string? Telefon { get; set; }

    public string? Email { get; set; }

    public int MitgliedsstatusId { get; set; }

    public DateTime? Eintrittsdatum { get; set; }

    public DateTime? Austrittsdatum { get; set; }

    public int? RegisterId { get; set; }

    public int? UserId { get; set; }

    public DateTime CreatedAt { get; set; }

    // Initialisierung auf den DB-Default: EF's Sentinel-Mechanik erkennt sonst
    // ein explizites `false` nicht von "nicht gesetzt" (siehe HasSentinel im DbContext).
    public bool NimmtAnSpielterminenTeil { get; set; } = true;

    public bool BenachrichtigungPerEmail { get; set; } = true;

    public long? AltId { get; set; }

    public int? JackengroesseId { get; set; }

    public int? HosengroesseId { get; set; }

    public virtual StammdatenWert? Anrede { get; set; }

    public virtual ICollection<Ausruestungsgegenstand> Ausruestungsgegenstand { get; set; } = new List<Ausruestungsgegenstand>();

    public virtual ICollection<Erziehungsberechtigung> ErziehungsberechtigungErziehungsberechtigter { get; set; } = new List<Erziehungsberechtigung>();

    public virtual ICollection<Erziehungsberechtigung> ErziehungsberechtigungKind { get; set; } = new List<Erziehungsberechtigung>();

    public virtual StammdatenWert? Geschlecht { get; set; }

    public virtual StammdatenWert? Hosengroesse { get; set; }

    public virtual ICollection<Instrumentenzuordnung> Instrumentenzuordnung { get; set; } = new List<Instrumentenzuordnung>();

    /// Die Aemter dieses Mitglieds - seit dem 2026-09-15 mehrere statt des frueheren
    /// Kennzeichens `IstAusbilder`, das darin aufgegangen ist.
    public virtual ICollection<MitgliedAmt> MitgliedAmt { get; set; } = new List<MitgliedAmt>();

    /// Die Probenreihen, an denen dieses Mitglied teilnimmt - seit dem 2026-09-15 mehrere
    /// statt des frueheren Feldes `ProbenreiheId`.
    public virtual ICollection<MitgliedProbenreihe> MitgliedProbenreihe { get; set; } = new List<MitgliedProbenreihe>();

    public virtual StammdatenWert? Jackengroesse { get; set; }

    public virtual StammdatenWert Mitgliedsstatus { get; set; } = null!;

    public virtual ICollection<NachrichtEmpfaenger> NachrichtEmpfaenger { get; set; } = new List<NachrichtEmpfaenger>();

    public virtual ICollection<NachrichtZustellung> NachrichtZustellung { get; set; } = new List<NachrichtZustellung>();

    public virtual ICollection<ProbenAnwesenheit> ProbenAnwesenheit { get; set; } = new List<ProbenAnwesenheit>();

    public virtual StammdatenWert? Register { get; set; }

    public virtual ICollection<TerminAnwesenheit> TerminAnwesenheit { get; set; } = new List<TerminAnwesenheit>();

    public virtual ICollection<TerminZusage> TerminZusage { get; set; } = new List<TerminZusage>();

    public virtual User? User { get; set; }
}
