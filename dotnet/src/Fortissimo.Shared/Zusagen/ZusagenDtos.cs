using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared;

namespace Fortissimo.Shared.Zusagen;

/// Rohe Zeile von `TerminZusage` fuer `GET /termine/:terminId/zusagen` - inklusive `Uuid`.
/// Das ist kein Leck: Der Endpunkt ist hinter ADMINISTRATOR/VERWALTUNG verriegelt, und die
/// Verwaltung braucht die Kennung, um den Antwort-Link von Hand herauszugeben.
public sealed record ZusageDto(int Id, int TerminId, int MitgliedId, string Uuid, ZusageStatus Status);

/// Eckdaten des Termins zu einer Zusage - bewusst nur diese vier Felder plus der
/// Terminart-Name statt des ganzen Termins.
public sealed record ZusageTerminInfoDto(int Id, string Bezeichnung, DateTime Datum, TerminStatus Status, string Terminart);

public sealed record ZusageMitTerminDto(int Id, int TerminId, ZusageStatus Status, bool Anwesend, ZusageTerminInfoDto Termin);

public sealed record GeneriereErgebnisDto(int Angelegt, int BereitsVorhanden);

public sealed class CreateZusageDto
{
    [Required(ErrorMessage = "Mitglied ist erforderlich")]
    public int? MitgliedId { get; set; }
}

public sealed class GeneriereZusagenDto
{
    [Required(ErrorMessage = "Angabe zur Einschränkung ist erforderlich")]
    public bool? NurSpielterminteilnehmer { get; set; }
}

/// Kein `Feld&lt;T&gt;`: `Status` ist kein optionales PATCH-Feld, sondern bei jedem Aufruf
/// Pflicht - wie SetPasswordDto.Passwort in UserDtos.cs.
public sealed class UpdateZusageDto
{
    [Required(ErrorMessage = "Status ist erforderlich")]
    public ZusageStatus? Status { get; set; }
}
