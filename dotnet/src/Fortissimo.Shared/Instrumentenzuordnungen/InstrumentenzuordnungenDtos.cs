using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Instrumentenzuordnungen;

public sealed record InstrumentenzuordnungDto(int Id, int MitgliedId, int VortragsartId, int InstrumententypId, int Stimme);

public sealed class CreateInstrumentenzuordnungDto
{
    [Required(ErrorMessage = "Vortragsart ist erforderlich")]
    public int? VortragsartId { get; set; }

    [Required(ErrorMessage = "Instrumententyp ist erforderlich")]
    public int? InstrumententypId { get; set; }

    [Required(ErrorMessage = "Stimme ist erforderlich")]
    [Range(1, int.MaxValue, ErrorMessage = "Stimme muss mindestens 1 sein")]
    public int? Stimme { get; set; }
}

/// PATCH-DTO auf `Feld&lt;T&gt;`-Basis. Alle drei Spalten sind NOT NULL - keines der Felder
/// laesst sich auf null setzen.
public sealed class UpdateInstrumentenzuordnungDto
{
    [FeldPflicht<int?>(ErrorMessage = "Vortragsart darf nicht auf null gesetzt werden")]
    public Feld<int?> VortragsartId { get; set; }

    [FeldPflicht<int?>(ErrorMessage = "Instrumententyp darf nicht auf null gesetzt werden")]
    public Feld<int?> InstrumententypId { get; set; }

    [FeldPflicht<int?>(ErrorMessage = "Stimme darf nicht auf null gesetzt werden")]
    [FeldBereich(1, ErrorMessage = "Stimme muss mindestens 1 sein")]
    public Feld<int?> Stimme { get; set; }
}
