using System;
using System.Collections.Generic;

namespace Fortissimo.Data.Entitaeten;

public partial class PushAbo
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public string Endpoint { get; set; } = null!;

    public string P256dh { get; set; } = null!;

    public string Auth { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual User User { get; set; } = null!;
}
