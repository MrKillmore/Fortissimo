using System;
using System.Collections.Generic;
using Fortissimo.Shared;

namespace Fortissimo.Data.Entitaeten;

public partial class Einzelprobe
{
    public int Id { get; set; }

    public int ProbenreiheId { get; set; }

    public DateTime Datum { get; set; }

    public EinzelprobeStatus Status { get; set; }

    public string? AbweichenderProbenort { get; set; }

    public string? SonderausruestungsHinweis { get; set; }

    public string? Probenplan { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<ProbenAnwesenheit> ProbenAnwesenheit { get; set; } = new List<ProbenAnwesenheit>();

    public virtual Probenreihe Probenreihe { get; set; } = null!;
}
