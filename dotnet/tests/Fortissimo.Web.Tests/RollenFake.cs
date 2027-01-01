using System.Security.Claims;
using Fortissimo.Shared;
using Microsoft.AspNetCore.Components.Authorization;

namespace Fortissimo.Web.Tests;

/// Ein Anmeldezustand mit genau einer Rolle - ohne Token, Browserspeicher und Erneuerung.
/// Der Anspruchstyp ist `ClaimTypes.Role` und der Wert der Enum-Name, genau wie in
/// FortissimoAuthStateProvider.GetAuthenticationStateAsync - sonst prueft der Test etwas
/// anderes als die Anwendung tut. Der Authentifizierungstyp ("fortissimo") ist notwendig:
/// Eine ClaimsIdentity ohne ihn gilt als nicht angemeldet, und IsInRole liefert dann false,
/// egal welche Ansprueche sie traegt.
public sealed class RollenFake(Role? rolle) : AuthenticationStateProvider
{
    public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
        Task.FromResult(new AuthenticationState(rolle is null
            ? new ClaimsPrincipal(new ClaimsIdentity())
            : new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, "wer@test.local"), new Claim(ClaimTypes.Role, rolle.ToString()!)],
                "fortissimo"))));
}
