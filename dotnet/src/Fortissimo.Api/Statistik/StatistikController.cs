using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Statistik;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Statistik;

[ApiController, Route("statistik"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class StatistikController(StatistikService service) : ControllerBase
{
    [HttpGet("mitglieder")]
    public Task<MitgliederStatistikDto> GetMitglieder() => service.GetMitgliederStatistik();

    [HttpGet("ausruestung")]
    public Task<AusruestungsStatistikDto> GetAusruestung() => service.GetAusruestungsStatistik();

    [HttpGet("notenarchiv")]
    public Task<NotenarchivStatistikDto> GetNotenarchiv() => service.GetNotenarchivStatistik();

    [HttpGet("termine")]
    public Task<TerminStatistikDto> GetTermine() => service.GetTerminStatistik();

    [HttpGet("zuverlaessigkeit")]
    public Task<ZuverlaessigkeitStatistikDto> GetZuverlaessigkeit() => service.GetZuverlaessigkeitStatistik();

    /// <summary>Returns the invitations behind a member's quota.</summary>
    /// <param name="id">The member.</param>
    /// <param name="art">Which invitations are listed.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the invitations.</returns>
    [HttpGet("zuverlaessigkeit/{id:int}")]
    public Task<ZusagenDetailDto> GetZusagenDetail(int id, [FromQuery] ZusagenDetailArt art = ZusagenDetailArt.Zusagen) =>
        service.GetZusagenDetail(id, art);

    /// <summary>Returns the key figures per calendar year.</summary>
    /// <returns>A task that represents the asynchronous operation. The task result contains one entry per year.</returns>
    [HttpGet("jahre")]
    public Task<List<JahresUeberblickDto>> GetJahre() => service.GetJahresUeberblick();

    [HttpGet("probenplanung")]
    public Task<ProbenplanungStatistikDto> GetProbenplanung() => service.GetProbenplanungStatistik();

    [HttpGet("mitglied/{id:int}")]
    public Task<MitgliedZusageStatistikDto> GetMitglied(int id) => service.GetMitgliedZusageStatistik(id);

    [HttpGet("kunde/{id:int}")]
    public Task<KundeAuftrittsStatistikDto> GetKunde(int id) => service.GetKundeAuftrittsStatistik(id);
}
