using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class Erziehungsberechtigung
{
    public int Id { get; set; }

    public int KindId { get; set; }

    public int ErziehungsberechtigterId { get; set; }

    public virtual Mitglied Erziehungsberechtigter { get; set; } = null!;

    public virtual Mitglied Kind { get; set; } = null!;
}
