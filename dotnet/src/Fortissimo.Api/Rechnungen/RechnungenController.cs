using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Rechnungen;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Rechnungen;

[ApiController, Authorize(Roles = Rollen.Verwaltend)]
public sealed class RechnungenController(RechnungenService service, DateianhaengeService dateien) : ControllerBase
{
    [HttpGet("rechnungen")]
    public Task<List<RechnungMitTerminDto>> FindAll() => service.FindAll();

    [HttpPost("termine/{terminId:int}/rechnung")]
    public async Task<IActionResult> Create(int terminId)
    {
        var benutzer = User.Nutzlast();
        return StatusCode(201, await service.Create(terminId, benutzer.Sub));
    }

    [HttpPatch("rechnungen/{id:int}")]
    public Task<RechnungDto> Update(int id, [FromBody] UpdateRechnungDto? dto) =>
        service.Update(id, dto!);

    /// Loescht die Rechnung samt dem erzeugten PDF - beides gehoert zusammen, und erst
    /// danach laesst sich am Termin eine neue erzeugen (je Termin ist nur eine moeglich).
    [HttpDelete("rechnungen/{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await dateien.VerlangeRechtAnVereinsdateien(await service.DateiIds(id), null, User.IsInRole(Rollen.NurAdministrator));
        await service.Delete(id);
        return NoContent();
    }
}
