using System.ComponentModel.DataAnnotations;

namespace Fortissimo.Shared.Stammblaetter;

/// <summary>
/// Welche Datensätze gedruckt werden sollen.
///
/// „Einer / eine Auswahl / alle" ist **kein** eigenes Merkmal, sondern nur die Länge
/// dieser Liste - deshalb gibt es keinen zweiten Endpunkt für den Einzelfall.
/// </summary>
public sealed class StammblattAnfrageDto
{
    [Required(ErrorMessage = "Es muss mindestens ein Datensatz angegeben werden")]
    [MinLength(1, ErrorMessage = "Es muss mindestens ein Datensatz angegeben werden")]
    public List<int>? Ids { get; set; }
}
