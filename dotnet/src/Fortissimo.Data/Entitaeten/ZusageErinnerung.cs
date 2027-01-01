using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class ZusageErinnerung
{
    public int Id { get; set; }

    public int TerminZusageId { get; set; }

    public DateTime GesendetAm { get; set; }

    public virtual TerminZusage TerminZusage { get; set; } = null!;
}
