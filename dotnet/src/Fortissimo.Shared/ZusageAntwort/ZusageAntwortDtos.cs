using System.ComponentModel.DataAnnotations;
using Fortissimo.Shared;

namespace Fortissimo.Shared.ZusageAntwort;

/// Was der Antwort-Link ohne Anmeldung preisgeben darf - bewusst nicht mehr als das
/// (siehe ZusageAntwortService: weder E-Mail-Adresse noch Mitglieds-Id noch andere
/// Termine).
public sealed record ZusageAnsichtDto(
    string MitgliedName, string Bezeichnung, DateTime Datum, string? Treffpunkt, string? TreffpunktUhrzeit,
    string? Auftrittsort, string? AuftrittsortUhrzeit, ZusageStatus Status, DateTime AntwortBis, bool AntwortMoeglich);

/// Bewusst ohne OFFEN: Eine gegebene Antwort laesst sich aendern, nicht zuruecknehmen.
public sealed class AntworteDto
{
    [Required(ErrorMessage = "Status ist erforderlich")]
    [AllowedValues(ZusageStatus.ZUGESAGT, ZusageStatus.ABGESAGT, ErrorMessage = "Status muss ZUGESAGT oder ABGESAGT sein")]
    public ZusageStatus? Status { get; set; }
}
