using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Fortissimo.Api.Common;

/// Weist eine Anfrage ab, deren Rumpf fehlt - einmal zentral statt an jedem Endpunkt.
///
/// **Warum die DTO-Parameter trotzdem nullbar bleiben muessen:** Ein nicht-nullbarer
/// `[FromBody]`-Parameter laesst ASP.NET Core die Sache selbst regeln, und zwar schlechter
/// (am 2026-09-15 gemessen):
///
/// - ganz ohne Content-Header antwortet es **415** im eigenen ProblemDetails-Format
///   (`type`, `title`, `traceId`) - eine Form, die `ApiFehler.Lies` in der Oberflaeche gar
///   nicht lesen kann;
/// - bei leerem Rumpf kommen die englischen Framework-Meldungen durch ("A non-empty request
///   body is required.", "The dto field is required.").
///
/// Mit nullbarem Parameter nimmt der Binder die Abwesenheit klaglos hin, und diese Wache
/// macht daraus die deutsche 400, die das ganze Backend sonst auch liefert.
public sealed class RumpfWache : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext ctx)
    {
        foreach (var p in ctx.ActionDescriptor.Parameters)
        {
            if (p.BindingInfo?.BindingSource != BindingSource.Body) continue;
            if (ctx.ActionArguments.TryGetValue(p.Name, out var wert) && wert is null)
                throw HttpFehler.Ungueltig("Ungültige Anfrage");
        }
    }

    public void OnActionExecuted(ActionExecutedContext ctx) { }
}
