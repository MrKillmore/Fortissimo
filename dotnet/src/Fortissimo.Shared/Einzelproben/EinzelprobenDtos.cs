using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;
using Fortissimo.Shared;

namespace Fortissimo.Shared.Einzelproben;

public sealed record EinzelprobeDto(
    int Id, int ProbenreiheId, DateTime Datum, EinzelprobeStatus Status, string? AbweichenderProbenort,
    string? SonderausruestungsHinweis, string? Probenplan, DateTime CreatedAt);

public sealed class CreateEinzelprobeDto
{
    [Required(ErrorMessage = "Datum ist erforderlich")]
    public DateTime? Datum { get; set; }

    public EinzelprobeStatus? Status { get; set; }
    public string? AbweichenderProbenort { get; set; }
    public string? SonderausruestungsHinweis { get; set; }
    public string? Probenplan { get; set; }
}

public sealed class UpdateEinzelprobeDto
{
    // Datum ist in der Datenbank NOT NULL: der Patch darf es auslassen, aber nicht auf null setzen.
    [FeldPflicht<DateTime?>(ErrorMessage = "Datum darf nicht auf null gesetzt werden")]
    public Feld<DateTime?> Datum { get; set; }

    [FeldPflicht<EinzelprobeStatus?>(ErrorMessage = "Status darf nicht auf null gesetzt werden")]
    public Feld<EinzelprobeStatus?> Status { get; set; }

    public Feld<string> AbweichenderProbenort { get; set; }
    public Feld<string> SonderausruestungsHinweis { get; set; }
    public Feld<string> Probenplan { get; set; }
}

public sealed class SetAnwesenheitDto
{
    [Required(ErrorMessage = "Mitglied-IDs sind erforderlich")]
    [ArrayEindeutig]
    public List<int> MitgliedIds { get; set; } = null!;
}
