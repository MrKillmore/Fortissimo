using Fortissimo.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Tests.Infrastruktur;

/// Test-only: pinnt die Rollenpruefung. `TokenDienst.Pruefregeln` setzt `RoleClaimType =
/// "role"`, wodurch ASP.NET-eigenes `[Authorize(Roles = ...)]`/`User.IsInRole(...)` ohne
/// einen eigenen RolesGuard greift (Abweichung vom NestJS-Original, siehe Task-8-Bericht).
/// Ohne einen echten rollenbeschraenkten Endpunkt in Fortissimo.Api (der erste kommt erst
/// mit Task 9/10) waere diese Kette unbeobachtet - ein versehentlich entferntes
/// RoleClaimType wuerde erst dort auffallen, und zwar dadurch, dass Administratoren
/// ploetzlich abgelehnt werden (fail-closed, aber still).
[ApiController]
[Route("test/rollen-vertrag")]
[Authorize(Roles = nameof(Role.ADMINISTRATOR))]
public sealed class RollenVertragController : ControllerBase
{
    [HttpGet]
    public object Get() => new { ok = true };
}
