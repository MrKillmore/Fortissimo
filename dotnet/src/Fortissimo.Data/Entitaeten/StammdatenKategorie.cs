using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class StammdatenKategorie
{
    public int Id { get; set; }

    public string Key { get; set; } = null!;

    public string Label { get; set; } = null!;

    public virtual ICollection<StammdatenWert> Werte { get; set; } = new List<StammdatenWert>();
}
