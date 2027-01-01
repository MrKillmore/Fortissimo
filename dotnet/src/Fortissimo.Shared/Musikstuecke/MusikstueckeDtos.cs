using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Musikstuecke;

public sealed record MusikstueckDto(
    int Id, long? AltId, string Titel, string? Komponist, string? Arrangeur, string? Verlag, int? GenreId,
    int VortragsartId, bool Repertoire, int? Schwierigkeitsgrad, int? DauerMinuten, string? Taktart, string? Tonart,
    DateTime CreatedAt);

public sealed class CreateMusikstueckDto
{
    private string _titel = null!;

    [Required(ErrorMessage = "Titel ist erforderlich")]
    [MinLength(1, ErrorMessage = "Titel darf nicht leer sein")]
    public string Titel { get => _titel; set => _titel = value?.Trim()!; }

    public string? Komponist { get; set; }
    public string? Arrangeur { get; set; }
    public string? Verlag { get; set; }
    public int? GenreId { get; set; }

    [Required(ErrorMessage = "Vortragsart ist erforderlich")]
    public int VortragsartId { get; set; }

    public bool? Repertoire { get; set; }

    [Range(1, 9, ErrorMessage = "Schwierigkeitsgrad muss zwischen 1 und 9 liegen")]
    public int? Schwierigkeitsgrad { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Dauer muss mindestens 1 Minute sein")]
    public int? DauerMinuten { get; set; }

    public string? Taktart { get; set; }
    public string? Tonart { get; set; }
}

/// PATCH-DTO auf `Feld&lt;T&gt;`-Basis. Komponist/Arrangeur/Verlag/Genre/Taktart/Tonart sind
/// echte Nullable-Spalten und bleiben loeschbar; Titel (Pflichttext) und VortragsartId
/// (Pflicht-Fremdschluessel) lassen sich nicht auf null setzen.
public sealed class UpdateMusikstueckDto
{
    private Feld<string> _titel;

    [FeldMindestlaenge(1, ErrorMessage = "Titel darf nicht leer sein")]
    public Feld<string> Titel
    {
        get => _titel;
        set => _titel = value is { Gesetzt: true, Wert: not null } ? Feld<string>.Mit(value.Wert.Trim()) : value;
    }

    public Feld<string> Komponist { get; set; }
    public Feld<string> Arrangeur { get; set; }
    public Feld<string> Verlag { get; set; }
    public Feld<int?> GenreId { get; set; }

    [FeldPflicht<int?>(ErrorMessage = "Vortragsart darf nicht auf null gesetzt werden")]
    public Feld<int?> VortragsartId { get; set; }

    public Feld<bool?> Repertoire { get; set; }

    [FeldBereich(1, 9, ErrorMessage = "Schwierigkeitsgrad muss zwischen 1 und 9 liegen")]
    public Feld<int?> Schwierigkeitsgrad { get; set; }

    [FeldBereich(1, ErrorMessage = "Dauer muss mindestens 1 Minute sein")]
    public Feld<int?> DauerMinuten { get; set; }

    public Feld<string> Taktart { get; set; }
    public Feld<string> Tonart { get; set; }
}
