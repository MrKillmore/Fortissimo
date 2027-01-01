using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Einzelproben;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Einzelproben;

/// Kein gemeinsames Routenpraefix: die Liste haengt unter `probenreihen/{probenreiheId}/...`,
/// die uebrigen Endpunkte liegen flach unter `einzelproben/{id}`.
[ApiController, Authorize(Roles = Rollen.Verwaltend)]
public sealed class EinzelprobenController(EinzelprobenService service) : ControllerBase
{
    [HttpGet("probenreihen/{probenreiheId:int}/einzelproben")]
    public Task<List<EinzelprobeDto>> FindAllForProbenreihe(int probenreiheId) => service.FindAllForProbenreihe(probenreiheId);

    [HttpPost("probenreihen/{probenreiheId:int}/einzelproben")]
    public async Task<IActionResult> Create(int probenreiheId, [FromBody] CreateEinzelprobeDto? dto) =>
        StatusCode(201, await service.Create(probenreiheId, dto!));

    [HttpGet("einzelproben/{id:int}")]
    public Task<EinzelprobeDto> FindById(int id) => service.FindById(id);

    [HttpPatch("einzelproben/{id:int}")]
    public Task<EinzelprobeDto> Update(int id, [FromBody] UpdateEinzelprobeDto? dto) =>
        service.Update(id, dto!);

    [HttpDelete("einzelproben/{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await service.Delete(id);
        return NoContent();
    }

    [HttpGet("einzelproben/{id:int}/anwesenheit")]
    public Task<List<int>> GetAnwesenheit(int id) => service.GetAnwesenheit(id);

    [HttpPut("einzelproben/{id:int}/anwesenheit")]
    public async Task<object> SetAnwesenheit(int id, [FromBody] SetAnwesenheitDto? dto)
    {
        await service.SetAnwesenheit(id, dto!.MitgliedIds);
        return new { success = true };
    }
}
