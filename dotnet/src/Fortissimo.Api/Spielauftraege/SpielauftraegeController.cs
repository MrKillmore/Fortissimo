using Fortissimo.Api.Dateianhaenge;
using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Spielauftraege;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Spielauftraege;

[ApiController, Authorize(Roles = Rollen.Verwaltend)]
public sealed class SpielauftraegeController(SpielauftraegeService service, DateianhaengeService dateien) : ControllerBase
{
    [HttpGet("spielauftraege")]
    public Task<List<SpielauftragMitTerminDto>> FindAll() => service.FindAll();

    [HttpPost("termine/{terminId:int}/spielauftrag")]
    public async Task<IActionResult> Create(int terminId)
    {
        var benutzer = User.Nutzlast();
        return StatusCode(201, await service.Create(terminId, benutzer.Sub));
    }

    [HttpPatch("spielauftraege/{id:int}")]
    public Task<SpielauftragDto> UpdateStatus(int id, [FromBody] UpdateSpielauftragDto? dto) =>
        service.UpdateStatus(id, dto!.Status!.Value);

    /// Loescht den Spielauftrag samt dem erzeugten PDF - beides gehoert zusammen, und erst
    /// danach laesst sich am Termin ein neuer erzeugen (je Termin ist nur einer moeglich).
    [HttpDelete("spielauftraege/{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await dateien.VerlangeRechtAnVereinsdateien(await service.DateiIds(id), null, User.IsInRole(Rollen.NurAdministrator));
        await service.Delete(id);
        return NoContent();
    }
}
