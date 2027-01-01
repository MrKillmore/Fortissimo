using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class ProbenAnwesenheit
{
    public int Id { get; set; }

    public int EinzelprobeId { get; set; }

    public int MitgliedId { get; set; }

    public virtual Einzelprobe Einzelprobe { get; set; } = null!;

    public virtual Mitglied Mitglied { get; set; } = null!;
}
