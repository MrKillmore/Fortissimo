using System.ComponentModel.DataAnnotations;

namespace Fortissimo.Shared.Termine;

/// <summary>
/// Der Auftrag, alle Mitglieder mit einer Zusage an einem Termin vorab zu benachrichtigen.
/// </summary>
public sealed class VorabbenachrichtigungDto
{
    /// <summary>
    /// Die Höchstlänge des Vortextes in Zeichen.
    /// </summary>
    public const int VortextMaxLaenge = 2000;

    /// <summary>
    /// Ein freier Text, der vor den Termindetails steht; leer oder <see langword="null"/> lässt ihn weg.
    /// </summary>
    [MaxLength(VortextMaxLaenge, ErrorMessage = "Der Vortext darf höchstens 2000 Zeichen lang sein")]
    public string? Vortext { get; init; }
}
