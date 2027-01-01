using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Terminarten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Terminarten;

[ApiController, Route("terminarten"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class TerminartenController(TerminartenService service) : ControllerBase
{
    [HttpGet]
    public Task<List<TerminartDto>> FindAll() => service.FindAll();

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTerminartDto? dto) =>
        StatusCode(201, await service.Create(dto!));

    [HttpPatch("{id:int}")]
    public Task<TerminartDto> Update(int id, [FromBody] UpdateTerminartDto? dto) =>
        service.Update(id, dto!);
}
