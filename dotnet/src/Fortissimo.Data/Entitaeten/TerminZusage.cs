using System;
using System.Collections.Generic;
using Fortissimo.Shared;

namespace Fortissimo.Data.Entitaeten;

public partial class TerminZusage
{
    public int Id { get; set; }

    public int TerminId { get; set; }

    public int MitgliedId { get; set; }

    public string Uuid { get; set; } = null!;

    public ZusageStatus Status { get; set; }

    public virtual Mitglied Mitglied { get; set; } = null!;

    public virtual Termin Termin { get; set; } = null!;

    public virtual ICollection<ZusageErinnerung> ZusageErinnerung { get; set; } = new List<ZusageErinnerung>();
}
