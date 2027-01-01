using System;
using System.Collections.Generic;
using Fortissimo.Shared;

namespace Fortissimo.Data.Entitaeten;

public partial class Spielauftrag
{
    public int Id { get; set; }

    public int TerminId { get; set; }

    public SpielauftragStatus Status { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? VersendetAm { get; set; }

    public string? VersendetAn { get; set; }

    public int? DateianhangId { get; set; }

    public virtual Dateianhang? Dateianhang { get; set; }

    public virtual Termin Termin { get; set; } = null!;
}
