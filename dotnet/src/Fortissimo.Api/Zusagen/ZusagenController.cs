using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Zusagen;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Zusagen;

/// Kein gemeinsames Routenpraefix: verschachtelte Endpunkte unter `termine/{terminId}/...`
/// und `mitglieder/{mitgliedId}/...`, die uebrigen flach unter `zusagen/{id}`.
[ApiController, Authorize(Roles = Rollen.Verwaltend)]
public sealed class ZusagenController(ZusagenService service) : ControllerBase
{
    [HttpGet("termine/{terminId:int}/zusagen")]
    public Task<List<ZusageDto>> FindAllForTermin(int terminId) => service.FindAllForTermin(terminId);

    [HttpGet("mitglieder/{mitgliedId:int}/zusagen")]
    public Task<List<ZusageMitTerminDto>> FindAllForMitglied(int mitgliedId) => service.FindAllForMitglied(mitgliedId);

    [HttpPost("termine/{terminId:int}/zusagen")]
    public async Task<IActionResult> Create(int terminId, [FromBody] CreateZusageDto? dto) =>
        StatusCode(201, await service.Create(terminId, dto!));

    [HttpPost("termine/{terminId:int}/zusagen/generieren")]
    public async Task<IActionResult> Generiere(int terminId, [FromBody] GeneriereZusagenDto? dto)
    {
        // 201 wie bei Create oben, obwohl hier nichts Einzelnes entsteht - der Vertrag
        // gegenueber dem Frontend steht so fest.
        return StatusCode(201, await service.Generiere(terminId, dto!.NurSpielterminteilnehmer!.Value));
    }

    [HttpPatch("zusagen/{id:int}")]
    public Task<ZusageDto> Update(int id, [FromBody] UpdateZusageDto? dto) =>
        service.Update(id, dto!);

    [HttpDelete("zusagen/{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await service.Delete(id);
        return NoContent();
    }

    /// **Die eine Ausnahme von 204**: Die Oberflaeche meldet "n Zusagen entfernt" und
    /// braucht die Zahl dafuer. Jedes andere DELETE antwortet leer (Befund B2); das
    /// frueher ueberall mitgeschickte `success: true` war Erbe der NestJS-Fassung und
    /// sagte nichts, was der Statuscode nicht schon sagt.
    [HttpDelete("termine/{terminId:int}/zusagen")]
    public async Task<object> DeleteAllForTermin(int terminId)
    {
        var geloescht = await service.DeleteAllForTermin(terminId);
        return new { geloescht };
    }
}
