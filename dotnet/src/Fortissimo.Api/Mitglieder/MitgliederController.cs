using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Mitglieder;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Mitglieder;

[ApiController, Route("mitglieder"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class MitgliederController(MitgliederService service, JubilaeenService jubilaeen) : ControllerBase
{
    [HttpGet]
    public Task<List<MitgliedDto>> FindAll() => service.FindAll();

    /// <summary>
    /// Liefert die Vereinsjubiläen (die Jahre stehen in den Optionen) aktiver Mitglieder für das laufende und das nächste Jahr.
    /// </summary>
    /// <returns>Eine Task mit den Jubiläen.</returns>
    [HttpGet("jubilaeen")]
    public Task<List<JubilaeumDto>> Jubilaeen() => jubilaeen.Liste(DateTime.UtcNow);

    [HttpGet("{id:int}")]
    public Task<MitgliedDto> FindOne(int id) => service.FindById(id);

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateMitgliedDto? dto) =>
        StatusCode(201, await service.Create(dto!));

    [HttpPatch("{id:int}")]
    public Task<MitgliedDto> Update(int id, [FromBody] UpdateMitgliedDto? dto) =>
        service.Update(id, dto!);
}
