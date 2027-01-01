using System.ComponentModel.DataAnnotations;

namespace Fortissimo.Shared.Erziehungsberechtigungen;

/// Bewusst nur diese vier Felder statt des ganzen Mitglieds: die Liste dient der Anzeige,
/// nicht dem Bearbeiten.
public sealed record ErziehungsberechtigterKurzDto(int Id, string Vorname, string Nachname, string? Mitgliedsnummer);

public sealed record ErziehungsberechtigungDto(
    int Id, int KindId, int ErziehungsberechtigterId, ErziehungsberechtigterKurzDto Erziehungsberechtigter);

public sealed class CreateErziehungsberechtigungDto
{
    [Required(ErrorMessage = "Erziehungsberechtigter ist erforderlich")]
    public int? ErziehungsberechtigterId { get; set; }
}
