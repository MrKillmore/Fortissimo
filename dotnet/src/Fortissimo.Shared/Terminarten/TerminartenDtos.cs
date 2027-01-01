using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Terminarten;

/// Lese-Form einer Mindestbesetzungs-Zeile, wie Prisma sie ueber
/// `include: { mindestbesetzung: true }` liefert - komplette Zeile inkl. eigener Id und
/// Fremdschluessel auf die Terminart. Bewusst eine eigene Form statt
/// `MindestbesetzungSchreibDto` im PATCH-DTO (siehe VortragsartZeileDto bei
/// Instrumententypen fuer dieselbe Ueberlegung): Id/TerminartId duerfen nie aus einer
/// GET-Antwort in ein PATCH zurueckwandern.
public sealed record MindestbesetzungZeileDto(int Id, int TerminartId, int InstrumententypId, int Stimme, int Anzahl);

/// `VortragsartId` ist ein StammdatenWert der Kategorie "vortragsarten" und darf `null`
/// sein - siehe Terminart.VortragsartId. Erst sie verbindet einen Termin mit den
/// Instrumentenzuordnungen der Mitglieder.
public sealed record TerminartDto(
    int Id, string Wert, int Sortierung, bool Aktiv, int? PreisvorschlagCent, bool FuerStatistik,
    int? VortragsartId, List<MindestbesetzungZeileDto> Mindestbesetzung);

public sealed class MindestbesetzungSchreibDto
{
    [Required(ErrorMessage = "Instrumententyp ist erforderlich")]
    public int InstrumententypId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Stimme muss mindestens 1 sein")]
    public int Stimme { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Anzahl muss mindestens 1 sein")]
    public int Anzahl { get; set; }
}

public sealed class CreateTerminartDto
{
    private string _wert = null!;

    [Required(ErrorMessage = "Wert ist erforderlich")]
    [MinLength(1, ErrorMessage = "Wert darf nicht leer sein")]
    public string Wert { get => _wert; set => _wert = value?.Trim()!; }

    [Range(0, int.MaxValue, ErrorMessage = "Preisvorschlag darf nicht negativ sein")]
    public int? PreisvorschlagCent { get; set; }

    public bool? FuerStatistik { get; set; }

    /// Optional - ohne sie kann die Besetzungsuebersicht eines Termins nicht zaehlen, aber
    /// die Terminart bleibt anlegbar.
    public int? VortragsartId { get; set; }

    [Required(ErrorMessage = "Mindestbesetzung ist erforderlich")]
    public List<MindestbesetzungSchreibDto> Mindestbesetzung { get; set; } = null!;
}

public sealed class UpdateTerminartDto
{
    private Feld<string> _wert;

    [FeldMindestlaenge(1, ErrorMessage = "Wert darf nicht leer sein")]
    public Feld<string> Wert
    {
        get => _wert;
        set => _wert = value is { Gesetzt: true, Wert: not null } ? Feld<string>.Mit(value.Wert.Trim()) : value;
    }

    [FeldBereich(0, ErrorMessage = "Preisvorschlag darf nicht negativ sein")]
    public Feld<int?> PreisvorschlagCent { get; set; }

    public Feld<bool?> Aktiv { get; set; }

    public Feld<bool?> FuerStatistik { get; set; }

    /// Ein gesetztes Feld mit dem Wert `null` loescht die Zuordnung ausdruecklich - deshalb
    /// `Feld<int?>` und keine Pflichtpruefung darauf.
    public Feld<int?> VortragsartId { get; set; }

    [FeldPflicht<List<MindestbesetzungSchreibDto>>(ErrorMessage = "Mindestbesetzung darf nicht auf null gesetzt werden")]
    public Feld<List<MindestbesetzungSchreibDto>> Mindestbesetzung { get; set; }
}
