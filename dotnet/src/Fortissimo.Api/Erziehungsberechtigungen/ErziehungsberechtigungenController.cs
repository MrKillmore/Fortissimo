using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Erziehungsberechtigungen;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Erziehungsberechtigungen;

/// Absichtlich ohne gemeinsames Routenpraefix: zwei Endpunkte haengen verschachtelt unter
/// `mitglieder/{kindId}/erziehungsberechtigte`, einer flach unter
/// `erziehungsberechtigungen/{id}`.
[ApiController, Authorize(Roles = Rollen.Verwaltend)]
public sealed class ErziehungsberechtigungenController(ErziehungsberechtigungenService service) : ControllerBase
{
    [HttpGet("mitglieder/{kindId:int}/erziehungsberechtigte")]
    public Task<List<ErziehungsberechtigungDto>> FindAllForKind(int kindId) => service.FindAllForKind(kindId);

    [HttpPost("mitglieder/{kindId:int}/erziehungsberechtigte")]
    public async Task<IActionResult> Create(int kindId, [FromBody] CreateErziehungsberechtigungDto? dto) =>
        StatusCode(201, await service.Create(kindId, dto!.ErziehungsberechtigterId!.Value));

    [HttpDelete("erziehungsberechtigungen/{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await service.Delete(id);
        return NoContent();
    }
}
