using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Musikstuecke;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Musikstuecke;

[ApiController, Route("musikstuecke"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class MusikstueckeController(MusikstueckeService service) : ControllerBase
{
    [HttpGet]
    public Task<List<MusikstueckDto>> FindAll() => service.FindAll();

    [HttpGet("{id:int}")]
    public Task<MusikstueckDto> FindOne(int id) => service.FindById(id);

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateMusikstueckDto? dto) =>
        StatusCode(201, await service.Create(dto!));

    [HttpPatch("{id:int}")]
    public Task<MusikstueckDto> Update(int id, [FromBody] UpdateMusikstueckDto? dto) =>
        service.Update(id, dto!);
}
