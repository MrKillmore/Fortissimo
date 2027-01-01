using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Probenreihen;

public sealed record ProbenreiheDto(
    int Id, string Wert, int? Wochentag, string? Startzeit, string? Endzeit, string? Probenort, int Sortierung, bool Aktiv);

public sealed class CreateProbenreiheDto
{
    private string _wert = null!;

    [Required(ErrorMessage = "Wert ist erforderlich")]
    [MinLength(1, ErrorMessage = "Wert darf nicht leer sein")]
    public string Wert { get => _wert; set => _wert = value?.Trim()!; }

    [Range(1, 7, ErrorMessage = "Wochentag muss zwischen 1 und 7 liegen")]
    public int? Wochentag { get; set; }

    public string? Startzeit { get; set; }

    public string? Endzeit { get; set; }

    public string? Probenort { get; set; }

    public int? Sortierung { get; set; }
}

/// PATCH-DTO auf `Feld&lt;T&gt;`-Basis (siehe UpdateUserDto). Wochentag/Startzeit/Endzeit/
/// Probenort sind nullbar und bleiben loeschbar (ein explizites `null` loescht die Spalte,
/// siehe ProbenreihenRepository.Update). Nur Sortierung/Aktiv sind NOT NULL und behalten die
/// "gesetzt, aber null wird uebergangen"-Regel von `UpdateUserDto.Aktiv`; Wert kann fachlich
/// ohnehin nicht leer werden (`FeldMindestlaenge`).
public sealed class UpdateProbenreiheDto
{
    private Feld<string> _wert;

    [FeldMindestlaenge(1, ErrorMessage = "Wert darf nicht leer sein")]
    public Feld<string> Wert
    {
        get => _wert;
        set => _wert = value is { Gesetzt: true, Wert: not null } ? Feld<string>.Mit(value.Wert.Trim()) : value;
    }

    [FeldBereich(1, 7, ErrorMessage = "Wochentag muss zwischen 1 und 7 liegen")]
    public Feld<int?> Wochentag { get; set; }

    public Feld<string> Startzeit { get; set; }

    public Feld<string> Endzeit { get; set; }

    public Feld<string> Probenort { get; set; }

    public Feld<int?> Sortierung { get; set; }

    public Feld<bool?> Aktiv { get; set; }
}
