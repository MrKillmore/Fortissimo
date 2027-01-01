using System.Security.Claims;
using Fortissimo.Api.Auth;

namespace Fortissimo.Api.Common;

public static class AngemeldeterBenutzer
{
    public static JwtNutzlast Nutzlast(this ClaimsPrincipal p) => TokenDienst.AusClaims(p);
}
