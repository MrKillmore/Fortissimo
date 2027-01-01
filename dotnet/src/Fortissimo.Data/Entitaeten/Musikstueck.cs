using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class Musikstueck
{
    public int Id { get; set; }

    public string Titel { get; set; } = null!;

    public string? Komponist { get; set; }

    public int? GenreId { get; set; }

    public int VortragsartId { get; set; }

    public bool Repertoire { get; set; }

    public int? Schwierigkeitsgrad { get; set; }

    public int? DauerMinuten { get; set; }

    public string? Taktart { get; set; }

    public string? Tonart { get; set; }

    public DateTime CreatedAt { get; set; }

    public string? Arrangeur { get; set; }

    public string? Verlag { get; set; }

    public long? AltId { get; set; }

    public virtual StammdatenWert? Genre { get; set; }

    public virtual StammdatenWert Vortragsart { get; set; } = null!;
}
