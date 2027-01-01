using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Instrumententypen;

/// Wire-Form der Zuordnungstabelle `InstrumententypVortragsart` (nur die beiden
/// Fremdschluessel, wie Prisma sie ueber `include: { vortragsarten: true }` liefert -
/// die Zuordnung traegt keine eigene Id). Bewusst eine eigene Lese-Form statt der
/// flachen `VortragsartIds`-Liste im PATCH-DTO: eine GET-Antwort darf nie unveraendert
/// in ein PATCH zurueckgeschickt werden koennen (siehe Konzept-Merker
/// nested-response-roundtrip-validation-bug) - hier ist es durch den abweichenden
/// Feldnamen und die abweichende Form strukturell ausgeschlossen.
public sealed record VortragsartZeileDto(int InstrumententypId, int VortragsartId);

public sealed record InstrumententypDto(int Id, string Wert, int Sortierung, bool Aktiv, List<VortragsartZeileDto> Vortragsarten);

public sealed class CreateInstrumententypDto
{
    private string _wert = null!;

    [Required(ErrorMessage = "Wert ist erforderlich")]
    [MinLength(1, ErrorMessage = "Wert darf nicht leer sein")]
    public string Wert { get => _wert; set => _wert = value?.Trim()!; }

    public int? Sortierung { get; set; }

    [Required(ErrorMessage = "Vortragsart-Eignung ist erforderlich")]
    public List<int> VortragsartIds { get; set; } = null!;
}

public sealed class UpdateInstrumententypDto
{
    private Feld<string> _wert;

    [FeldMindestlaenge(1, ErrorMessage = "Wert darf nicht leer sein")]
    public Feld<string> Wert
    {
        get => _wert;
        set => _wert = value is { Gesetzt: true, Wert: not null } ? Feld<string>.Mit(value.Wert.Trim()) : value;
    }

    public Feld<int?> Sortierung { get; set; }

    public Feld<bool?> Aktiv { get; set; }

    [FeldPflicht<List<int>>(ErrorMessage = "Vortragsart-Eignung darf nicht auf null gesetzt werden")]
    public Feld<List<int>> VortragsartIds { get; set; }
}
