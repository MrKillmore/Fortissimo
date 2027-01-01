using Fortissimo.Api.Common;
using Fortissimo.Shared.ZusageAntwort;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.ZusageAntwort;

/// Bewusst **ohne** Rollenpruefung/Anmeldung ([AllowAnonymous] statt
/// `[Authorize(Roles = ...)]`): Der Link aus der Erinnerungsmail soll ohne Anmeldung
/// funktionieren, sonst koennten Mitglieder ohne Benutzerkonto und
/// Erziehungsberechtigte gar nicht antworten. Das Geheimnis ist die UUID.
[ApiController, Route("zusage-antwort"), AllowAnonymous]
public sealed class ZusageAntwortController(ZusageAntwortService service) : ControllerBase
{
    [HttpGet("{uuid}")]
    public Task<ZusageAnsichtDto> Zeige(string uuid) => service.Zeige(uuid);

    [HttpPost("{uuid}")]
    public async Task<IActionResult> Antworte(string uuid, [FromBody] AntworteDto? dto)
    {
        await service.Antworte(uuid, dto!.Status!.Value);
        return NoContent();
    }
}
