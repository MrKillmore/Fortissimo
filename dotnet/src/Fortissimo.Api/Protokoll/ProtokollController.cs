using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Protokoll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Protokoll;

/// Nur der Administrator: Das Protokoll zeigt Anmeldeversuche und Adressen.
[ApiController, Route("protokoll"), Authorize(Roles = Rollen.NurAdministrator)]
public sealed class ProtokollController(IProtokoll protokoll) : ControllerBase
{
    // `filter` ist ueber [FromQuery] gebunden - anders als bei [FromBody] baut der
    // ComplexObjectModelBinder hier immer eine Instanz, auch ohne Querystring-Parameter;
    // der "[FromBody]-Fallstrick" (nullable + Null-Check, siehe AuthController/
    // UsersController) betrifft nur Rumpf-DTOs.
    [HttpGet]
    public Task<List<ProtokollEintragDto>> Liste([FromQuery] ProtokollFilterDto filter) => protokoll.Liste(filter);

    // Nest: `@HttpCode(HttpStatus.OK)` auf `bereinigen` - anders
    // als bei UsersController.Create/SetPassword bleibt es hier beim ASP.NET-Standard
    // (200) fuer eine direkt zurueckgegebene Nutzlast, kein `StatusCode(201, ...)` noetig.
    [HttpPost("bereinigen")]
    public Task<BereinigungsErgebnis> Bereinige() => protokoll.Bereinige(DateTime.UtcNow, User.Nutzlast().Email);
}
