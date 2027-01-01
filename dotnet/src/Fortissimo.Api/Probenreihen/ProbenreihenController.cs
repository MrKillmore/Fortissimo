using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Probenreihen;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Probenreihen;

[ApiController, Route("probenreihen"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class ProbenreihenController(ProbenreihenService service) : ControllerBase
{
    [HttpGet]
    public Task<List<ProbenreiheDto>> FindAll() => service.FindAll();

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateProbenreiheDto? dto) =>
        StatusCode(201, await service.Create(dto!));

    [HttpPatch("{id:int}")]
    public Task<ProbenreiheDto> Update(int id, [FromBody] UpdateProbenreiheDto? dto) =>
        service.Update(id, dto!);
}
