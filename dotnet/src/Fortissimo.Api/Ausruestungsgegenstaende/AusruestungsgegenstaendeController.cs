using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Ausruestungsgegenstaende;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Ausruestungsgegenstaende;

[ApiController, Route("ausruestungsgegenstaende"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class AusruestungsgegenstaendeController(AusruestungsgegenstaendeService service) : ControllerBase
{
    [HttpGet]
    public Task<List<AusruestungsgegenstandDto>> FindAll() => service.FindAll();

    [HttpGet("{id:int}")]
    public Task<AusruestungsgegenstandDto> FindOne(int id) => service.FindById(id);

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateAusruestungsgegenstandDto? dto) =>
        StatusCode(201, await service.Create(dto!));

    [HttpPatch("{id:int}")]
    public Task<AusruestungsgegenstandDto> Update(int id, [FromBody] UpdateAusruestungsgegenstandDto? dto) =>
        service.Update(id, dto!);
}
