using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class TerminAnwesenheit
{
    public int Id { get; set; }

    public int TerminId { get; set; }

    public int MitgliedId { get; set; }

    public virtual Mitglied Mitglied { get; set; } = null!;

    public virtual Termin Termin { get; set; } = null!;
}
