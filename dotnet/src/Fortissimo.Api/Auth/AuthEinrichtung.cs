using Fortissimo.Api.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Fortissimo.Api.Auth;

public static class AuthEinrichtung
{
    public static IServiceCollection AddFortissimoAuth(this IServiceCollection s, Konfiguration konfig)
    {
        s.AddSingleton<TokenDienst>();
        s.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.MapInboundClaims = false;                  // "sub" bleibt "sub"
            o.TokenValidationParameters = TokenDienst.Pruefregeln(konfig.JwtAccessSecret);
            o.Events = new JwtBearerEvents
            {
                // Nest antwortet ohne Token mit { statusCode: 401, message: "Unauthorized" }.
                OnChallenge = ctx => { ctx.HandleResponse(); return FehlerMiddleware.Schreibe(ctx.HttpContext, 401, "Unauthorized", "Unauthorized"); },
                OnForbidden = ctx => FehlerMiddleware.Schreibe(ctx.HttpContext, 403, "Forbidden resource", "Forbidden"),
                OnTokenValidated = Tokenwache.Pruefe,
            };
        });
        s.AddAuthorization();
        // faktor kommt aus dem konfig-Parameter (nicht aus DI): AddRateLimiter baut seine
        // Optionen einmalig beim Start auf, ein Delegat mit Zugriff auf den bereits
        // vorhandenen konfig-Wert ist einfacher als ein IOptions<RateLimiterOptions>-Umweg.
        s.AddRateLimiter(o => RateLimits.Einrichten(o, konfig.RateLimitFaktor));
        return s;
    }

    public static WebApplication UseFortissimoAuth(this WebApplication app)
    {
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }
}
