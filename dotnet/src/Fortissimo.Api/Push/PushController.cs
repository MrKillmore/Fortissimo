using Fortissimo.Api.Common;
using Fortissimo.Shared.Push;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Push;

/// Jedes angemeldete Konto darf seine eigenen Geraete an- und abmelden - das ist keine
/// Verwaltungsaufgabe, sondern eine persoenliche Einstellung. Kein Rollen-Filter: jede
/// Rolle darf.
[ApiController, Route("push"), Authorize]
public sealed class PushController(IPush push) : ControllerBase
{
    /// Der oeffentliche VAPID-Schluessel. Kein Geheimnis - der Browser braucht ihn, um
    /// ein Abo anzulegen.
    [HttpGet("schluessel")]
    public PushSchluesselAntwort Schluessel() => new(push.OeffentlicherSchluessel, push.IstAktiv);

    // Beide DTO-Parameter sind bewusst nullable ([FromBody] Dto? statt Dto): Sonst haengt
    // ASP.NET an nicht-nullable [FromBody]-Referenztypen zusaetzlich zur eigentlichen
    // Fehlermeldung ein "The dto field is required." an ctx.ModelState an.
    [HttpPost("abo")]
    public async Task<IActionResult> Abonniere([FromBody] PushAboDto? dto)
    {
        await push.Abonniere(User.Nutzlast().Sub, new PushAboDaten(dto!.Endpoint, dto.P256dh, dto.Auth));
        return NoContent();
    }

    [HttpPost("abo/kuendigen")]
    public async Task<IActionResult> Kuendige([FromBody] PushKuendigungDto? dto)
    {
        await push.Kuendige(User.Nutzlast().Sub, dto!.Endpoint);
        return NoContent();
    }
}
