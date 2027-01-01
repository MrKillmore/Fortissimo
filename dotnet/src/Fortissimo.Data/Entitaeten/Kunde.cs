using System;
using System.Collections.Generic;
using Fortissimo.Shared;

namespace Fortissimo.Data.Entitaeten;

public partial class Kunde
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public KundeStatus Status { get; set; }

    public string? Ansprechpartner { get; set; }

    public string? Strasse { get; set; }

    public string? Plz { get; set; }

    public string? Ort { get; set; }

    public string? Telefon { get; set; }

    public string? Email { get; set; }

    public string? StandardAuftrittsort { get; set; }

    public string? StandardAuftrittsortUhrzeit { get; set; }

    public string? StandardTreffpunkt { get; set; }

    public string? StandardTreffpunktUhrzeit { get; set; }

    public string? StandardAblaufplan { get; set; }

    public int? StandardDauerGesamtMinuten { get; set; }

    public int? StandardDauerAuftrittMinuten { get; set; }

    public DateTime CreatedAt { get; set; }

    public long? AltId { get; set; }

    public virtual ICollection<Termin> Termin { get; set; } = new List<Termin>();
}
