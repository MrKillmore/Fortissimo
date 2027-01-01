using System;
using System.Collections.Generic;
using Fortissimo.Shared;

namespace Fortissimo.Data.Entitaeten;

public partial class NachrichtZustellung
{
    public int Id { get; set; }

    public int NachrichtId { get; set; }

    public int MitgliedId { get; set; }

    public NachrichtKanal Kanal { get; set; }

    public string? Adresse { get; set; }

    public ZustellStatus Status { get; set; }

    public string? Fehlertext { get; set; }

    public DateTime? VersuchtAm { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Mitglied Mitglied { get; set; } = null!;

    public virtual Nachricht Nachricht { get; set; } = null!;
}
