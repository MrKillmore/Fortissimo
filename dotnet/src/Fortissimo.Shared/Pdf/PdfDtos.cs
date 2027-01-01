using System.ComponentModel.DataAnnotations;

namespace Fortissimo.Shared.Pdf;

/// Druckt eine beliebige Bildschirmliste. Titel, Spaltenkoepfe und Zeilen kommen fertig vom
/// Frontend - bereits gefiltert und sortiert.
public sealed class DruckeListeDto
{
    [Required(ErrorMessage = "Titel ist erforderlich")]
    [MinLength(1, ErrorMessage = "Titel darf nicht leer sein")]
    public string? Titel { get; set; }

    [Required(ErrorMessage = "Spalten sind erforderlich")]
    [MinLength(1, ErrorMessage = "Spalten dürfen nicht leer sein")]
    public List<string>? Spalten { get; set; }

    // Jede Zeile ist eine Liste von Zellen-Texten. Leere Liste ist bewusst erlaubt - dann
    // druckt man einen Kopf mit dem Hinweis, dass nichts uebrig blieb.
    [Required(ErrorMessage = "Zeilen sind erforderlich")]
    public List<List<string>>? Zeilen { get; set; }
}
