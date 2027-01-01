using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Nachrichten;
using Fortissimo.Shared.Protokoll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Nachrichten;

[ApiController, Route("nachrichten"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class NachrichtenController(NachrichtenService service) : ControllerBase
{
    [HttpGet]
    public Task<List<NachrichtDto>> FindAll() => service.FindAll();

    [HttpGet("{id:int}")]
    public Task<NachrichtDto> FindOne(int id) => service.FindById(id);

    /// Die Bereinigung von Hand anstossen - dieselbe Regel wie der naechtliche Lauf
    /// (NachrichtenBereinigung).
    [HttpPost("bereinigen")]
    public Task<BereinigungsErgebnis> Bereinige() => service.Bereinige(DateTime.UtcNow);

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateNachrichtDto? dto)
    {
        // Das Anlegen antwortet mit 201, nicht mit dem Standard 200.
        return StatusCode(201, await service.Create(dto!, User.Nutzlast().Sub));
    }

    [HttpPost("{id:int}/erneut-senden")]
    public async Task<IActionResult> ErneutSenden(int id)
    {
        await service.ErneutSenden(id);
        // 202 ohne Rumpf: Der Versand laeuft im Hintergrund weiter.
        return Accepted();
    }
}
