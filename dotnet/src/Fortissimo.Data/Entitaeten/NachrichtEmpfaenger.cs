using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class NachrichtEmpfaenger
{
    public int Id { get; set; }

    public int NachrichtId { get; set; }

    public int MitgliedId { get; set; }

    public virtual Mitglied Mitglied { get; set; } = null!;

    public virtual Nachricht Nachricht { get; set; } = null!;
}
