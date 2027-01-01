using System;
using System.Collections.Generic;
using Fortissimo.Shared;

namespace Fortissimo.Data.Entitaeten;

public partial class Termin
{
    public int Id { get; set; }

    public string Bezeichnung { get; set; } = null!;

    public DateTime Datum { get; set; }

    public int TerminartId { get; set; }

    public int? PreisCent { get; set; }

    public TerminStatus Status { get; set; }

    public bool OeffentlichSichtbar { get; set; }

    public string? Auftrittsort { get; set; }

    public string? AuftrittsortUhrzeit { get; set; }

    public string? Treffpunkt { get; set; }

    public string? TreffpunktUhrzeit { get; set; }

    public int? DauerGesamtMinuten { get; set; }

    public int? DauerAuftrittMinuten { get; set; }

    public string? Ablaufplan { get; set; }

    public DateTime? ZusageAblaufdatum { get; set; }

    public DateTime CreatedAt { get; set; }

    public int? KundeId { get; set; }

    /// <summary>Gets or sets the name of a deleted customer, or <see langword="null"/>.</summary>
    public string? KundeName { get; set; }

    public DateTime? ErinnerungVorTerminGesendetAm { get; set; }

    public long? AltId { get; set; }

    public virtual Kunde? Kunde { get; set; }

    public virtual Rechnung? Rechnung { get; set; }

    public virtual Spielauftrag? Spielauftrag { get; set; }

    public virtual ICollection<TerminAnwesenheit> TerminAnwesenheit { get; set; } = new List<TerminAnwesenheit>();

    public virtual ICollection<TerminMindestbesetzung> TerminMindestbesetzung { get; set; } = new List<TerminMindestbesetzung>();

    public virtual ICollection<TerminZusage> TerminZusage { get; set; } = new List<TerminZusage>();

    public virtual Terminart Terminart { get; set; } = null!;
}
