using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class Probenreihe
{
    public int Id { get; set; }

    public string Wert { get; set; } = null!;

    public int? Wochentag { get; set; }

    public string? Startzeit { get; set; }

    public string? Endzeit { get; set; }

    public string? Probenort { get; set; }

    public int Sortierung { get; set; }

    // Initialisierung auf den DB-Default: EF's Sentinel-Mechanik erkennt sonst
    // ein explizites `false` nicht von "nicht gesetzt" (siehe HasSentinel im DbContext).
    public bool Aktiv { get; set; } = true;

    public virtual ICollection<Einzelprobe> Einzelprobe { get; set; } = new List<Einzelprobe>();

    /// Die Teilnehmer dieser Reihe - seit dem 2026-09-15 ueber die Zuordnungstabelle, weil
    /// ein Mitglied in mehreren Reihen sein kann.
    public virtual ICollection<MitgliedProbenreihe> MitgliedProbenreihe { get; set; } = new List<MitgliedProbenreihe>();
}
