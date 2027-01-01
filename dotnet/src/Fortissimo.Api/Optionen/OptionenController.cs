using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Optionen;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Optionen;

/// <summary>Represents the endpoints of the options; the management role reads, the administrator changes.</summary>
/// <param name="service">The options service.</param>
[ApiController, Route("optionen"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class OptionenController(OptionenService service) : ControllerBase
{
    /// <summary>Returns the options.</summary>
    /// <returns>A task that represents the asynchronous operation. The task result contains the options.</returns>
    [HttpGet]
    public Task<OptionenDto> Lade() => service.Lade();

    /// <summary>Changes the options.</summary>
    /// <param name="dto">The new values.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the saved options.</returns>
    [Authorize(Roles = Rollen.NurAdministrator)]
    [HttpPatch]
    public Task<OptionenDto> Speichere([FromBody] UpdateOptionenDto? dto) => service.Speichere(dto!);
}
