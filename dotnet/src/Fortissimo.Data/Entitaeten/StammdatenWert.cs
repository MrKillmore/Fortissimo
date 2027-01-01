using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class StammdatenWert
{
    public int Id { get; set; }

    public int KategorieId { get; set; }

    public string Wert { get; set; } = null!;

    public int Sortierung { get; set; }

    // Initialisierung auf den DB-Default: EF's Sentinel-Mechanik erkennt sonst
    // ein explizites `false` nicht von "nicht gesetzt" (siehe HasSentinel im DbContext).
    public bool Aktiv { get; set; } = true;

    public virtual ICollection<Ausruestungsgegenstand> Ausruestungsgegenstand { get; set; } = new List<Ausruestungsgegenstand>();

    public virtual ICollection<Dateianhang> Dateianhang { get; set; } = new List<Dateianhang>();

    public virtual ICollection<Instrumentenzuordnung> Instrumentenzuordnung { get; set; } = new List<Instrumentenzuordnung>();

    public virtual StammdatenKategorie Kategorie { get; set; } = null!;

    /// Traegt dieser Wert die Kategorie "aemter", haengen hier die Mitglieder, die das Amt
    /// bekleiden.
    public virtual ICollection<MitgliedAmt> MitgliedAmt { get; set; } = new List<MitgliedAmt>();

    public virtual ICollection<Mitglied> MitgliedAnrede { get; set; } = new List<Mitglied>();

    public virtual ICollection<Mitglied> MitgliedGeschlecht { get; set; } = new List<Mitglied>();

    public virtual ICollection<Mitglied> MitgliedHosengroesse { get; set; } = new List<Mitglied>();

    public virtual ICollection<Mitglied> MitgliedJackengroesse { get; set; } = new List<Mitglied>();

    public virtual ICollection<Mitglied> MitgliedMitgliedsstatus { get; set; } = new List<Mitglied>();

    public virtual ICollection<Mitglied> MitgliedRegister { get; set; } = new List<Mitglied>();

    public virtual ICollection<Musikstueck> MusikstueckGenre { get; set; } = new List<Musikstueck>();

    public virtual ICollection<Musikstueck> MusikstueckVortragsart { get; set; } = new List<Musikstueck>();

    /// Traegt dieser Wert die Kategorie "vortragsarten", haengen hier die Terminarten, die in
    /// dieser Vortragsart gespielt werden.
    public virtual ICollection<Terminart> TerminartVortragsart { get; set; } = new List<Terminart>();

    public virtual ICollection<Instrumententyp> Instrumententyp { get; set; } = new List<Instrumententyp>();
}
