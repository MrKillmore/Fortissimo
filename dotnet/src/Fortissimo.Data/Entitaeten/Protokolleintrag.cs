using System;
using System.Collections.Generic;
using Fortissimo.Shared;

namespace Fortissimo.Data.Entitaeten;

public partial class Protokolleintrag
{
    public int Id { get; set; }

    public DateTime Zeitpunkt { get; set; }

    public ProtokollStufe Stufe { get; set; }

    public ProtokollBereich Bereich { get; set; }

    public string Text { get; set; } = null!;

    public string? Details { get; set; }

    public string? Benutzer { get; set; }
}
