using Fortissimo.Api.Common;
using Fortissimo.Data;
using Fortissimo.Shared.Version;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Fortissimo.Api.Version;

[ApiController]
[Route("version")]
public sealed class VersionController(VersionService versionService, FortissimoDbContext db) : ControllerBase
{
    /// Nummer und Vereinsname - **ohne Anmeldung**, weil die Anmeldeseite beides braucht,
    /// bevor irgendjemand angemeldet ist.
    [HttpGet]
    [AllowAnonymous]
    public VersionsInfo Get() => versionService.Get();

    /// Der Aenderungsverlauf - **nur fuer Angemeldete**.
    ///
    /// Er hing bis zum 2026-09-18 an der Antwort oben und war damit fuer jeden im Netz
    /// abrufbar, obwohl die Seite "Was ist neu" eine Anmeldung verlangt: Der Schutz sass
    /// allein in der Oberflaeche. Welche Rolle jemand hat, spielt keine Rolle - der
    /// Verlauf richtet sich an alle, die die Anwendung benutzen.
    [HttpGet("changelog")]
    [Authorize]
    public ChangelogAbschnitt[] Verlauf() => versionService.Verlauf();

    /// <summary>
    /// Sagt, ob der angemeldete Benutzer nach einer Änderung der Anwendung auf „Was ist neu“ hingewiesen werden soll.
    /// </summary>
    /// <returns>Eine Task mit der Antwort; <c>zeigen</c> ist wahr, solange es Neuigkeiten gibt, die der Benutzer noch nicht gesehen hat.</returns>
    [HttpGet("neuigkeiten")]
    [Authorize]
    public async Task<NeuigkeitenDto> Neuigkeiten()
    {
        var id = User.Nutzlast().Sub;
        var gesehen = await db.Users.Where(u => u.Id == id).Select(u => u.ZuletztGesehenVersion).SingleOrDefaultAsync();
        return new NeuigkeitenDto(Version.Neuigkeiten.Zeigen(gesehen, versionService.Get().Version));
    }

    /// <summary>
    /// Merkt sich, dass der angemeldete Benutzer „Was ist neu“ für die laufende Version gesehen hat.
    /// </summary>
    /// <returns>Eine Task mit der Antwort 204.</returns>
    [HttpPost("neuigkeiten/gesehen")]
    [Authorize]
    public async Task<IActionResult> NeuigkeitenGesehen()
    {
        var id = User.Nutzlast().Sub;
        var aktuell = versionService.Get().Version;
        await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.ZuletztGesehenVersion, aktuell));
        return NoContent();
    }
}
