using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Vereinsdaten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Vereinsdaten;

/// Briefkopf und Textbausteine. **Lesen** darf auch die Verwaltung - sie braucht die
/// Angaben, um zu sehen, ob eine Rechnung vollstaendig wird. **Aendern** darf nur der
/// Administrator: es sind Grundeinstellungen mit steuerlicher Wirkung.
[ApiController, Route("vereinsdaten"), Authorize]
public sealed class VereinsdatenController(VereinsdatenService service) : ControllerBase
{
    [Authorize(Roles = Rollen.Verwaltend)]
    [HttpGet]
    public Task<VereinsdatenDto> Lade() => service.Lade();

    [Authorize(Roles = Rollen.Verwaltend)]
    [HttpGet("pflichtangaben")]
    public Task<PflichtangabenAntwort> Pflichtangaben() => service.PflichtangabenPruefen();

    [Authorize(Roles = Rollen.NurAdministrator)]
    [HttpPatch]
    public Task<VereinsdatenDto> Speichere([FromBody] UpdateVereinsdatenDto? dto) =>
        service.Speichere(dto!);

    [Authorize(Roles = Rollen.Verwaltend)]
    [HttpGet("druckvorlagen")]
    public Task<List<DruckvorlageDto>> LadeVorlagen() => service.LadeVorlagen();

    [Authorize(Roles = Rollen.NurAdministrator)]
    [HttpPatch("druckvorlagen/{dokumentart}")]
    public Task<DruckvorlageDto> SpeichereVorlage(Dokumentart dokumentart, [FromBody] UpdateDruckvorlageDto? dto) =>
        service.SpeichereVorlage(dokumentart, dto!);
}
