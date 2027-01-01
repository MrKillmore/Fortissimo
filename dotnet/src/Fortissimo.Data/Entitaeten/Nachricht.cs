using System;
using System.Collections.Generic;
using Fortissimo.Shared;

namespace Fortissimo.Data.Entitaeten;

public partial class Nachricht
{
    public int Id { get; set; }

    public string Betreff { get; set; } = null!;

    public string Text { get; set; } = null!;

    public NachrichtKanal[] Kanaele { get; set; } = [];

    public int? ErstelltVonUserId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ZustellungBeendetAm { get; set; }

    public DateTime? ZustellungGestartetAm { get; set; }

    public string? AnhangDateiname { get; set; }

    public string? AnhangInhalt { get; set; }

    public string? AnhangMimeType { get; set; }

    public virtual User? ErstelltVonUser { get; set; }

    public virtual ICollection<NachrichtEmpfaenger> NachrichtEmpfaenger { get; set; } = new List<NachrichtEmpfaenger>();

    public virtual ICollection<NachrichtZustellung> NachrichtZustellung { get; set; } = new List<NachrichtZustellung>();
}
