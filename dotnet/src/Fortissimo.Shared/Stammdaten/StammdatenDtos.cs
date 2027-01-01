using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Stammdaten;

public sealed record StammdatenKategorieDto(int Id, string Key, string Label);

public sealed record StammdatenWertDto(int Id, int KategorieId, string Wert, int Sortierung, bool Aktiv);

public sealed class CreateWertDto
{
    [Required(ErrorMessage = "Wert ist erforderlich")]
    [MinLength(1, ErrorMessage = "Wert darf nicht leer sein")]
    public string Wert { get; set; } = null!;

    public int? Sortierung { get; set; }

    public bool? Aktiv { get; set; }
}

public sealed class UpdateWertDto
{
    [FeldMindestlaenge(1, ErrorMessage = "Wert darf nicht leer sein")]
    public Feld<string> Wert { get; set; }

    public Feld<int?> Sortierung { get; set; }

    public Feld<bool?> Aktiv { get; set; }
}
