using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fortissimo.Api.Auth;

[ApiController, Route("auth")]
public sealed class AuthController(IAuthService auth, TokenDienst token) : ControllerBase
{
    // Alle fuenf DTO-Parameter sind bewusst nullable ([FromBody] Dto? statt Dto): ASP.NET
    // haengt an nicht-nullable [FromBody]-Referenztypen sonst zusaetzlich zur eigentlichen
    // Fehlermeldung ein "The dto field is required." an ctx.ModelState an (siehe
    // WireVertragController in den Tests, Task 5). Nullable vermeidet das; der explizite
    // Null-Check bleibt als Absicherung fuer den Sonderfall eines woertlichen
    // JSON-"null"-Rumpfs, den ModelState sonst als gueltig durchliesse.

    [HttpPost("login"), AllowAnonymous, EnableRateLimiting(RateLimits.Login)]
    public async Task<TokenPaar> Login([FromBody] LoginDto? dto)
    {
        // Protokolliert wird im Dienst, nicht hier: Ein Modul, ein Ort (Befund B6).
        var user = await auth.ValidateUser(dto!.Email, dto.Password)
            ?? throw HttpFehler.NichtAngemeldet("Ungültige Anmeldedaten");
        return auth.Login(user);
    }

    [HttpPost("refresh"), AllowAnonymous]
    public async Task<AccessTokenAntwort> Refresh([FromBody] RefreshDto? dto)
    {
        var nutzlast = await token.PruefeRefreshToken(dto!.RefreshToken) ?? throw HttpFehler.NichtAngemeldet();
        return await auth.Refresh(nutzlast);
    }

    [HttpPost("passwort-aendern")]
    public async Task<IActionResult> PasswortAendern([FromBody] PasswortAendernDto? dto)
    {
        await auth.PasswortAendern(User.Nutzlast().Sub, dto!);
        return NoContent();
    }

    // Jeder Aufruf loest eine Mail aus - enger als die Anmeldung.
    [HttpPost("passwort-vergessen"), AllowAnonymous, EnableRateLimiting(RateLimits.PasswortVergessen)]
    public async Task<MeldungAntwort> PasswortVergessen([FromBody] PasswortVergessenDto? dto)
    {
        await auth.PasswortVergessen(dto!);
        return new MeldungAntwort("Falls ein Konto zu dieser Adresse existiert, wurde eine E-Mail verschickt.");
    }

    [HttpPost("passwort-zuruecksetzen"), AllowAnonymous, EnableRateLimiting(RateLimits.PasswortZuruecksetzen)]
    public async Task<IActionResult> PasswortZuruecksetzen([FromBody] PasswortZuruecksetzenDto? dto)
    {
        await auth.PasswortZuruecksetzen(dto!);
        return NoContent();
    }
}
