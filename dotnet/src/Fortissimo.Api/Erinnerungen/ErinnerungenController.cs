using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Erinnerungen;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Erinnerungen;

/// Stoesst den Erinnerungslauf von Hand an, statt bis zum naechsten Morgen zu warten -
/// etwa direkt nachdem die Zusagen fuer einen Termin erzeugt wurden.
///
/// Gefahrlos wiederholbar: Der Lauf haelt sich an dieselbe Staffelung wie der taegliche,
/// ein zweiter Klick verschickt also nichts doppelt.
[ApiController, Route("erinnerungen"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class ErinnerungenController(ErinnerungenService service) : ControllerBase
{
    [HttpPost("jetzt")]
    public async Task<ErinnerungenLaufDto> Jetzt()
    {
        var jetzt = DateTime.UtcNow;
        var zusagen = await service.ZusageErinnerungen(jetzt);
        var termine = await service.TerminErinnerungen(jetzt);
        return new ErinnerungenLaufDto(zusagen, termine);
    }

    /// Erinnert die offenen Zusager EINES Termins statt aller offenen Zusagen.
    [HttpPost("termin/{id:int}")]
    public async Task<ErinnerungenFuerTerminDto> FuerTermin(int id)
    {
        var zusagen = await service.ZusageErinnerungen(DateTime.UtcNow, id);
        return new ErinnerungenFuerTerminDto(zusagen);
    }
}
