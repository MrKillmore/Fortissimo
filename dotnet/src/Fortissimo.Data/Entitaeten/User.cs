using System;
using System.Collections.Generic;
using Fortissimo.Shared;

namespace Fortissimo.Data.Entitaeten;

public partial class User
{
    public int Id { get; set; }

    public string Email { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public Role Role { get; set; }

    public DateTime CreatedAt { get; set; }

    // Initialisierung auf den DB-Default: EF's Sentinel-Mechanik erkennt sonst
    // ein explizites `false` nicht von "nicht gesetzt" (siehe HasSentinel im DbContext).
    // Initialisierung auf den DB-Default: EF's Sentinel-Mechanik erkennt sonst
    // ein explizites `false` nicht von "nicht gesetzt" (siehe HasSentinel im DbContext).
    public bool Aktiv { get; set; } = true;

    public bool MussPasswortAendern { get; set; }

    public int TokenVersion { get; set; }

    /// <summary>Gets or sets die Version der Anwendung, für die der Benutzer „Was ist neu“ zuletzt gesehen hat; <see langword="null"/>, solange er es nie gesehen hat.</summary>
    public string? ZuletztGesehenVersion { get; set; }

    public virtual ICollection<Dateianhang> Dateianhang { get; set; } = new List<Dateianhang>();

    public virtual Mitglied? Mitglied { get; set; }

    public virtual ICollection<Nachricht> Nachricht { get; set; } = new List<Nachricht>();

    public virtual ICollection<PasswordResetToken> PasswordResetToken { get; set; } = new List<PasswordResetToken>();

    public virtual ICollection<PushAbo> PushAbo { get; set; } = new List<PushAbo>();
}
