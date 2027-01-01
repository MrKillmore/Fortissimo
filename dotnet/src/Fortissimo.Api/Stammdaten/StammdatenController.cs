using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Stammdaten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Stammdaten;

/// Nur GET ist fuer alle angemeldeten Personen offen (Formulare lesen Stammdaten);
/// Anlegen und Aendern bleibt Administration und Verwaltung vorbehalten.
[ApiController, Route("stammdaten"), Authorize]
public sealed class StammdatenController(StammdatenService service) : ControllerBase
{
    [HttpGet]
    public Task<List<StammdatenKategorieDto>> ListKategorien() => service.ListKategorien();

    [HttpGet("{kategorieKey}")]
    public Task<List<StammdatenWertDto>> List(string kategorieKey, [FromQuery] string? alle) =>
        service.ListWerte(kategorieKey, alle == "1");

    [Authorize(Roles = Rollen.Verwaltend)]
    [HttpPost("{kategorieKey}")]
    public async Task<IActionResult> Create(string kategorieKey, [FromBody] CreateWertDto? dto) =>
        StatusCode(201, await service.CreateWert(kategorieKey, dto!));

    [Authorize(Roles = Rollen.Verwaltend)]
    [HttpPatch("werte/{id:int}")]
    public Task<StammdatenWertDto> Update(int id, [FromBody] UpdateWertDto? dto) =>
        service.UpdateWert(id, dto!);
}
