using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Instrumentenzuordnungen;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Instrumentenzuordnungen;

/// Absichtlich ohne gemeinsames Routenpraefix: zwei Endpunkte haengen verschachtelt unter
/// `mitglieder/{mitgliedId}/...`, zwei flach unter `instrumentenzuordnungen/{id}`.
[ApiController, Authorize(Roles = Rollen.Verwaltend)]
public sealed class InstrumentenzuordnungenController(InstrumentenzuordnungenService service) : ControllerBase
{
    [HttpGet("mitglieder/{mitgliedId:int}/instrumentenzuordnungen")]
    public Task<List<InstrumentenzuordnungDto>> FindAllForMitglied(int mitgliedId) => service.FindAllForMitglied(mitgliedId);

    [HttpPost("mitglieder/{mitgliedId:int}/instrumentenzuordnungen")]
    public async Task<IActionResult> Create(int mitgliedId, [FromBody] CreateInstrumentenzuordnungDto? dto) =>
        StatusCode(201, await service.Create(mitgliedId, dto!));

    [HttpPatch("instrumentenzuordnungen/{id:int}")]
    public Task<InstrumentenzuordnungDto> Update(int id, [FromBody] UpdateInstrumentenzuordnungDto? dto) =>
        service.Update(id, dto!);

    [HttpDelete("instrumentenzuordnungen/{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await service.Delete(id);
        return NoContent();
    }
}
