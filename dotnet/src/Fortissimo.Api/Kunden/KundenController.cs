using Fortissimo.Api.Common;
using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Shared.Kunden;
using Fortissimo.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Kunden;

[ApiController, Route("kunden"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class KundenController(
    KundenService service, KundenLoeschService loeschen, DateianhaengeService dateien) : ControllerBase
{
    [HttpGet]
    public Task<List<KundeDto>> FindAll() => service.FindAll();

    [HttpGet("{id:int}")]
    public Task<KundeDto> FindOne(int id) => service.FindById(id);

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateKundeDto? dto) =>
        StatusCode(201, await service.Create(dto!));

    [HttpPatch("{id:int}")]
    public Task<KundeDto> Update(int id, [FromBody] UpdateKundeDto? dto) =>
        service.Update(id, dto!);

    /// <summary>Returns what is attached to the customer and whether it may be deleted.</summary>
    /// <param name="id">The customer.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the preview.</returns>
    [HttpGet("{id:int}/loeschvorschau")]
    public Task<KundeLoeschVorschauDto> LoeschVorschau(int id) => loeschen.Vorschau(id);

    /// <summary>Deletes the customer; the appointments stay and keep the name.</summary>
    /// <param name="id">The customer.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains an empty response.</returns>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await dateien.VerlangeRechtAnVereinsdateien(await loeschen.DateiIds(id), null, User.IsInRole(Rollen.NurAdministrator));
        await loeschen.Loesche(id, User.Nutzlast().Email);
        return NoContent();
    }
}
