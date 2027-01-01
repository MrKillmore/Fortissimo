using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared;

namespace Fortissimo.Shared.Spielauftraege;

/// Eckdaten des Termins, mit denen `FindAll` die Zeile anreichert - bewusst nur diese zwei
/// Felder, kein ganzer Termin.
public sealed record SpielauftragTerminInfoDto(int Id, string Bezeichnung);

/// Die rohe Zeile, wie `Create`/`UpdateStatus` sie zurueckgeben - ohne den Termin, den diese
/// beiden Aufrufe nie mitladen (anders als `FindAll`, siehe <see cref="SpielauftragMitTerminDto"/>).
public sealed record SpielauftragDto(
    int Id, int TerminId, SpielauftragStatus Status, DateTime CreatedAt,
    DateTime? VersendetAm, string? VersendetAn, int? DateianhangId);

public sealed record SpielauftragMitTerminDto(
    int Id, int TerminId, SpielauftragStatus Status, DateTime CreatedAt,
    DateTime? VersendetAm, string? VersendetAn, int? DateianhangId, SpielauftragTerminInfoDto Termin);

/// Kein `Feld&lt;T&gt;`: `Status` ist kein optionales PATCH-Feld, sondern bei jedem Aufruf
/// Pflicht.
public sealed class UpdateSpielauftragDto
{
    [Required(ErrorMessage = "Status ist erforderlich")]
    public SpielauftragStatus? Status { get; set; }
}
