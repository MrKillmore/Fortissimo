using System.Security.Claims;
using System.Text;
using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Fortissimo.Api.Auth;

public sealed record JwtNutzlast(int Sub, string Email, Role Role, int TokenVersion, bool MussPasswortAendern);

/// HS256-Token. JsonWebTokenHandler statt JwtSecurityTokenHandler, weil nur er Zahlen
/// und Booleans typisiert in die Claims schreibt statt als Zeichenketten.
public sealed class TokenDienst(Konfiguration konfig)
{
    private static readonly JsonWebTokenHandler Handler = new() { SetDefaultTimesOnTokenCreation = false };
    public static readonly TimeSpan AccessLaufzeit = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan RefreshLaufzeit = TimeSpan.FromDays(30);

    public string ErzeugeAccessToken(JwtNutzlast n) => Erzeuge(n, konfig.JwtAccessSecret, AccessLaufzeit);
    public string ErzeugeRefreshToken(JwtNutzlast n) => Erzeuge(n, konfig.JwtRefreshSecret, RefreshLaufzeit);

    private static string Erzeuge(JwtNutzlast n, string secret, TimeSpan laufzeit)
    {
        var jetzt = DateTime.UtcNow;
        return Handler.CreateToken(new SecurityTokenDescriptor
        {
            Claims = new Dictionary<string, object>
            {
                ["sub"] = n.Sub, ["email"] = n.Email, ["role"] = n.Role.ToString(),
                ["tokenVersion"] = n.TokenVersion, ["mussPasswortAendern"] = n.MussPasswortAendern,
            },
            IssuedAt = jetzt, Expires = jetzt.Add(laufzeit),
            SigningCredentials = new SigningCredentials(Schluessel(secret), SecurityAlgorithms.HmacSha256),
        });
    }

    public static SymmetricSecurityKey Schluessel(string secret) => new(Encoding.UTF8.GetBytes(secret));

    public static TokenValidationParameters Pruefregeln(string secret) => new()
    {
        ValidateIssuer = false, ValidateAudience = false, ValidateLifetime = true, ClockSkew = TimeSpan.Zero,
        IssuerSigningKey = Schluessel(secret), NameClaimType = "email", RoleClaimType = "role",
        // Nur HS256 ist gueltig - ohne diese Einschraenkung wuerde jede andere
        // HMAC-Variante (z. B. HS384/HS512) mit demselben Schluessel ebenfalls durchgehen.
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
    };

    public async Task<JwtNutzlast?> PruefeRefreshToken(string token)
    {
        var ergebnis = await Handler.ValidateTokenAsync(token, Pruefregeln(konfig.JwtRefreshSecret));
        return ergebnis.IsValid ? AusClaims(new ClaimsPrincipal(ergebnis.ClaimsIdentity)) : null;
    }

    public static JwtNutzlast AusClaims(ClaimsPrincipal p) => new(
        int.Parse(p.FindFirst("sub")!.Value), p.FindFirst("email")!.Value, Enum.Parse<Role>(p.FindFirst("role")!.Value),
        int.Parse(p.FindFirst("tokenVersion")!.Value), bool.Parse(p.FindFirst("mussPasswortAendern")!.Value));
}
