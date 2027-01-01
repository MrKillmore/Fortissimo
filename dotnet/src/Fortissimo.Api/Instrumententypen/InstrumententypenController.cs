using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Instrumententypen;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Instrumententypen;

[ApiController, Route("instrumententypen"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class InstrumententypenController(InstrumententypenService service) : ControllerBase
{
    [HttpGet]
    public Task<List<InstrumententypDto>> FindAll() => service.FindAll();

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateInstrumententypDto? dto) =>
        StatusCode(201, await service.Create(dto!));

    [HttpPatch("{id:int}")]
    public Task<InstrumententypDto> Update(int id, [FromBody] UpdateInstrumententypDto? dto) =>
        service.Update(id, dto!);
}
