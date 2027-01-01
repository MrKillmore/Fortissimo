using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

namespace Fortissimo.Shared.Ausruestungsgegenstaende;

public sealed record AusruestungsgegenstandDto(
    int Id, int AusruestungstypId, int? InstrumententypId, string? Auspraegung, string? Inventarnummer,
    DateTime? Anschaffungsdatum, int? AnschaffungspreisCent, int? AusgegebenAnMitgliedId, DateTime? Ausgabedatum,
    bool Ausgemustert, DateTime CreatedAt);

public sealed class CreateAusruestungsgegenstandDto
{
    [Required(ErrorMessage = "Ausrüstungstyp ist erforderlich")]
    public int? AusruestungstypId { get; set; }

    public int? InstrumententypId { get; set; }

    public string? Auspraegung { get; set; }

    public string? Inventarnummer { get; set; }

    public DateTime? Anschaffungsdatum { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Anschaffungspreis darf nicht negativ sein")]
    public int? AnschaffungspreisCent { get; set; }

    public int? AusgegebenAnMitgliedId { get; set; }

    public DateTime? Ausgabedatum { get; set; }

    public bool? Ausgemustert { get; set; }
}

/// PATCH-DTO auf `Feld&lt;T&gt;`-Basis. Nur AusruestungstypId ist NOT NULL und laesst sich
/// nicht auf null setzen; alle uebrigen Felder sind echte Nullable-Spalten und bleiben
/// ueber `Feld&lt;T&gt;` loeschbar.
public sealed class UpdateAusruestungsgegenstandDto
{
    [FeldPflicht<int?>(ErrorMessage = "Ausrüstungstyp darf nicht auf null gesetzt werden")]
    public Feld<int?> AusruestungstypId { get; set; }

    public Feld<int?> InstrumententypId { get; set; }

    public Feld<string> Auspraegung { get; set; }

    public Feld<string> Inventarnummer { get; set; }

    public Feld<DateTime?> Anschaffungsdatum { get; set; }

    [FeldBereich(0, ErrorMessage = "Anschaffungspreis darf nicht negativ sein")]
    public Feld<int?> AnschaffungspreisCent { get; set; }

    public Feld<int?> AusgegebenAnMitgliedId { get; set; }

    public Feld<DateTime?> Ausgabedatum { get; set; }

    public Feld<bool?> Ausgemustert { get; set; }
}
