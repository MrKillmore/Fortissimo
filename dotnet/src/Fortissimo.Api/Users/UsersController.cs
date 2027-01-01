using Fortissimo.Api.Common;
using Fortissimo.Api.Protokoll;
using Fortissimo.Shared;
using Fortissimo.Shared.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Users;

[ApiController, Route("users"), Authorize(Roles = Rollen.NurAdministrator)]
public sealed class UsersController(UsersService service, IProtokoll protokoll) : ControllerBase
{
    // Alle drei DTO-Parameter, die einen Rumpf haben, sind bewusst nullable ([FromBody]
    // Dto? statt Dto) - siehe AuthController: sonst haengt ASP.NET an nicht-nullable
    // [FromBody]-Referenztypen zusaetzlich zur eigentlichen Fehlermeldung ein "The dto
    // field is required." an ctx.ModelState an. Der explizite Null-Check bleibt als
    // Absicherung fuer den Sonderfall eines woertlichen JSON-"null"-Rumpfs.

    [HttpGet]
    public Task<List<BenutzerDto>> FindAll() => service.FindAll();

    [HttpGet("{id:int}")]
    public Task<BenutzerDto> FindOne(int id) => service.FindById(id);

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUserDto? dto)
    {
        var aufrufer = User.Nutzlast();
        var user = await service.Create(dto!);
        await protokoll.Info(ProtokollBereich.BENUTZER, $"Benutzer angelegt: {dto!.Email} ({dto.Role})", benutzer: aufrufer.Email);
        return StatusCode(201, user);
    }

    [HttpPatch("{id:int}")]
    public async Task<BenutzerDto> Update(int id, [FromBody] UpdateUserDto? dto)
    {
        var aufrufer = User.Nutzlast();
        var user = await service.Update(id, dto!, aufrufer.Sub);
        // Was geaendert wurde, steht im Text - Rolle und Aktiv-Schalter sind die
        // Aenderungen, nach denen man spaeter sucht.
        var aenderungen = new List<string>();
        if (dto!.Role.Gesetzt) aenderungen.Add($"Rolle {dto.Role.Wert}");
        if (dto.Aktiv.Gesetzt) aenderungen.Add(dto.Aktiv.Wert == true ? "aktiviert" : "deaktiviert");
        if (dto.Email.Gesetzt) aenderungen.Add($"E-Mail {dto.Email.Wert}");
        if (dto.MitgliedId.Gesetzt) aenderungen.Add("Mitglied-Verknüpfung");
        var text = $"Benutzer geändert: {user.Email}" + (aenderungen.Count > 0 ? $" ({string.Join(", ", aenderungen)})" : "");
        await protokoll.Info(ProtokollBereich.BENUTZER, text, benutzer: aufrufer.Email);
        return user;
    }

    [HttpPost("{id:int}/passwort")]
    public async Task<IActionResult> SetPassword(int id, [FromBody] SetPasswordDto? dto)
    {
        var aufrufer = User.Nutzlast();
        var user = await service.SetPassword(id, dto!);
        await protokoll.Info(ProtokollBereich.BENUTZER, $"Passwort gesetzt für: {user.Email}", benutzer: aufrufer.Email);
        return StatusCode(201, user);
    }

    /// <summary>
    /// Löscht ein Benutzerkonto. Das Mitglied bleibt - es verliert nur seinen Zugang.
    ///
    /// **Der Protokolleintrag ist hier besonders wichtig:** Nach dem Löschen gibt es das
    /// Konto nicht mehr, und die Adresse steht nur noch im Ereignisprotokoll. Ohne ihn
    /// ließe sich später nicht klären, wer wann welchen Zugang entfernt hat. Deshalb
    /// liefert der Dienst die E-Mail zurück, obwohl der Aufrufer sie sonst nicht bräuchte.
    /// </summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var aufrufer = User.Nutzlast();
        var email = await service.Delete(id, aufrufer.Sub);
        await protokoll.Warnung(ProtokollBereich.BENUTZER, $"Benutzer gelöscht: {email}", benutzer: aufrufer.Email);
        return NoContent();
    }
}
