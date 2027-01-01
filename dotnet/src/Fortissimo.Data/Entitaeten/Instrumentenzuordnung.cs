using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class Instrumentenzuordnung
{
    public int Id { get; set; }

    public int MitgliedId { get; set; }

    public int VortragsartId { get; set; }

    public int InstrumententypId { get; set; }

    public int Stimme { get; set; }

    public virtual Instrumententyp Instrumententyp { get; set; } = null!;

    public virtual Mitglied Mitglied { get; set; } = null!;

    public virtual StammdatenWert Vortragsart { get; set; } = null!;
}
