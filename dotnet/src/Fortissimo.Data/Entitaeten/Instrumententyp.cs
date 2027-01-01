using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class Instrumententyp
{
    public int Id { get; set; }

    public string Wert { get; set; } = null!;

    public int Sortierung { get; set; }

    // Initialisierung auf den DB-Default: EF's Sentinel-Mechanik erkennt sonst
    // ein explizites `false` nicht von "nicht gesetzt" (siehe HasSentinel im DbContext).
    public bool Aktiv { get; set; } = true;

    public virtual ICollection<Ausruestungsgegenstand> Ausruestungsgegenstand { get; set; } = new List<Ausruestungsgegenstand>();

    public virtual ICollection<Instrumentenzuordnung> Instrumentenzuordnung { get; set; } = new List<Instrumentenzuordnung>();

    public virtual ICollection<TerminMindestbesetzung> TerminMindestbesetzung { get; set; } = new List<TerminMindestbesetzung>();

    public virtual ICollection<TerminartMindestbesetzung> TerminartMindestbesetzung { get; set; } = new List<TerminartMindestbesetzung>();

    public virtual ICollection<StammdatenWert> Vortragsart { get; set; } = new List<StammdatenWert>();
}
