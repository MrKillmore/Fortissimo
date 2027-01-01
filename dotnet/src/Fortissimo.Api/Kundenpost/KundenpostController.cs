using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Kundenpost;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Kundenpost;

/// Kundenkorrespondenz ist laut Konzept Verwaltung und Administrator vorbehalten.
/// Zwei Ressourcen ohne gemeinsame Wurzel - deshalb
/// kein Klassen-`[Route]`, jede Aktion traegt ihren vollen Pfad.
[ApiController, Authorize(Roles = Rollen.Verwaltend)]
public sealed class KundenpostController(KundenpostService service) : ControllerBase
{
    [HttpGet("spielauftraege/{id:int}/mailentwurf")]
    public Task<MailentwurfDto> EntwurfSpielauftrag(int id) => service.EntwurfSpielauftrag(id);

    [HttpPost("spielauftraege/{id:int}/senden")]
    public async Task<IActionResult> SendeSpielauftrag(int id, [FromBody] SendeKundenpostDto? dto)
    {
        await service.SendeSpielauftrag(id, dto!);
        return NoContent();
    }

    [HttpGet("rechnungen/{id:int}/mailentwurf")]
    public Task<MailentwurfDto> EntwurfRechnung(int id) => service.EntwurfRechnung(id);

    [HttpPost("rechnungen/{id:int}/senden")]
    public async Task<IActionResult> SendeRechnung(int id, [FromBody] SendeKundenpostDto? dto)
    {
        await service.SendeRechnung(id, dto!);
        return NoContent();
    }
}
