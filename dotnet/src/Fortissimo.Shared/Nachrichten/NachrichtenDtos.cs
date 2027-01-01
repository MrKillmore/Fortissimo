using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared.Json;

// NachrichtKanal/ZustellStatus liegen in Fortissimo.Shared (Enums.cs) - eine geschachtelte
// Namespace-Deklaration sieht sie nicht automatisch.
using Fortissimo.Shared;

namespace Fortissimo.Shared.Nachrichten;

/// Komplette Empfaenger-Zeile inkl. eigener Id und Fremdschluessel. Es gibt keinen
/// PATCH-Endpunkt fuer Nachrichten - sie sind unveraenderlich, entsprechend keine Gefahr,
/// dass diese Felder in ein PATCH zurueckechoen.
public sealed record NachrichtEmpfaengerDto(int Id, int NachrichtId, int MitgliedId);

/// Eine Zeile des Zustellprotokolls (siehe NachrichtZustellung, Fortissimo.Api.Benachrichtigungen).
public sealed record NachrichtZustellungDto(
    int Id, int NachrichtId, int MitgliedId, NachrichtKanal Kanal, string? Adresse,
    ZustellStatus Status, string? Fehlertext, DateTime? VersuchtAm, DateTime CreatedAt);

public sealed record NachrichtDto(
    int Id, string Betreff, string Text, NachrichtKanal[] Kanaele, int? ErstelltVonUserId, DateTime CreatedAt,
    DateTime? ZustellungGestartetAm, DateTime? ZustellungBeendetAm,
    string? AnhangDateiname, string? AnhangMimeType, string? AnhangInhalt,
    List<NachrichtEmpfaengerDto> Empfaenger, List<NachrichtZustellungDto> Zustellungen);

public sealed class CreateNachrichtDto
{
    private string _betreff = null!;
    private string _text = null!;

    [Required(ErrorMessage = "Betreff ist erforderlich")]
    [MinLength(1, ErrorMessage = "Betreff darf nicht leer sein")]
    public string Betreff { get => _betreff; set => _betreff = value?.Trim()!; }

    [Required(ErrorMessage = "Text ist erforderlich")]
    [MinLength(1, ErrorMessage = "Text darf nicht leer sein")]
    public string Text { get => _text; set => _text = value?.Trim()!; }

    [Required(ErrorMessage = "Kanäle sind erforderlich")]
    [MinLength(1, ErrorMessage = "Mindestens ein Kanal ist erforderlich")]
    [ArrayEindeutig]
    public List<NachrichtKanal> Kanaele { get; set; } = null!;

    [Required(ErrorMessage = "Empfänger sind erforderlich")]
    [MinLength(1, ErrorMessage = "Mindestens ein Empfänger ist erforderlich")]
    [ArrayEindeutig]
    public List<int> EmpfaengerMitgliedIds { get; set; } = null!;
}
