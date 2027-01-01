using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class TerminartMindestbesetzung
{
    public int Id { get; set; }

    public int TerminartId { get; set; }

    public int InstrumententypId { get; set; }

    public int Stimme { get; set; }

    public int Anzahl { get; set; }

    public virtual Instrumententyp Instrumententyp { get; set; } = null!;

    public virtual Terminart Terminart { get; set; } = null!;
}
