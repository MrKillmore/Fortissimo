using System.Text.Json;
using Fortissimo.Api.Protokoll;

namespace Fortissimo.Api.Common;

/// Nest-Fehlerformat fuer alles, was aus einem Endpunkt herausfaellt. Unerwartete
/// Fehler (nicht HttpFehler, nicht uebersetzbarer DB-Fehler) landen im Protokoll.
public sealed class FehlerMiddleware(RequestDelegate next, ILogger<FehlerMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext ctx, IProtokoll protokoll)
    {
        try { await next(ctx); }
        catch (Exception ex) when (!ctx.Response.HasStarted)
        {
            // Defense-in-depth neben JsonEinstellungen.Validierungsantwort (dort greift die
            // 413-Uebersetzung fuer den ueblichen Weg ueber [FromForm]/ReadFormAsync, siehe
            // Kommentar dort): sollte Kestrels MaxRequestBodySize (aus MAX_UPLOAD_MB) je
            // ausserhalb des Modelbindings zuschlagen, wird auch das zu einem sauberen
            // Nest-413 statt eines nackten Framework-Fehlers.
            var fehler = ex as HttpFehler ?? DatenbankFehler.Uebersetze(ex, ctx.Request.Method) ??
                (ex is Microsoft.AspNetCore.Http.BadHttpRequestException { StatusCode: 413 }
                    ? HttpFehler.ZuGross("Die Anfrage überschreitet die zulässige Größe")
                    : null);
            if (fehler is null)
            {
                logger.LogError(ex, "Unbehandelter Fehler bei {Methode} {Pfad}", ctx.Request.Method, ctx.Request.Path);
                // Erst die Antwort schreiben, dann protokollieren: das Protokoll (Task 6:
                // eine DB-gestuetzte Implementierung in derselben, gerade fehlgeschlagenen
                // Anfrage) darf die Fehlerantwort selbst nicht verhindern koennen - sonst
                // saehe der Client bei z. B. abgestuerzter Datenbank einen nackten
                // Kestrel-500 ohne Rumpf statt der zugesicherten {statusCode,message,error}-Form.
                await Schreibe(ctx, 500, "Internal server error", "Internal Server Error");
                try
                {
                    var benutzer = ctx.User.FindFirst("email")?.Value;
                    await protokoll.Fehler(Fortissimo.Shared.ProtokollBereich.SYSTEM, $"{ctx.Request.Method} {ctx.Request.Path}: {ex.Message}", ex.ToString(), benutzer);
                }
                catch (Exception protokollFehler)
                {
                    logger.LogError(protokollFehler, "Protokollierung des Fehlers selbst fehlgeschlagen");
                }
                return;
            }
            await Schreibe(ctx, fehler.StatusCode, fehler.Nachricht, fehler.Error);
        }
    }

    public static Task Schreibe(HttpContext ctx, int status, object message, string error)
    {
        ctx.Response.StatusCode = status;
        ctx.Response.ContentType = "application/json; charset=utf-8";
        return ctx.Response.WriteAsync(JsonSerializer.Serialize(new { statusCode = status, message, error }, JsonEinstellungen.Optionen));
    }
}
