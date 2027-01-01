using System.ComponentModel.DataAnnotations;

namespace Fortissimo.Shared.Protokoll;

using Fortissimo.Shared;

/// Filter fuer `IProtokoll.Liste`.
public sealed class ProtokollFilterDto
{
    public ProtokollStufe? Stufe { get; init; }
    public ProtokollBereich? Bereich { get; init; }
    [MaxLength(200, ErrorMessage = "Suche darf höchstens 200 Zeichen lang sein")] public string? Suche { get; init; }
    [Range(1, 500, ErrorMessage = "Limit muss zwischen 1 und 500 liegen")] public int? Limit { get; init; }
}

public sealed record ProtokollEintragDto(int Id, DateTime Zeitpunkt, ProtokollStufe Stufe, ProtokollBereich Bereich, string Text, string? Details, string? Benutzer);

public sealed record BereinigungsErgebnis(int Geloescht);
