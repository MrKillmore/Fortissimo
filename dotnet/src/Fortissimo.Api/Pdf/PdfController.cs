using Fortissimo.Api.Common;
using Fortissimo.Api.Vereinsdaten;
using Fortissimo.Shared;
using Fortissimo.Shared.Pdf;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Pdf;

/// Druckt eine beliebige Bildschirmliste. Die
/// beiden anderen Dokumente (Spielauftrag, Rechnung) haben keinen eigenen Endpunkt - sie
/// entstehen ausschliesslich beim Anlegen des jeweiligen Vorgangs (SpielauftraegeService,
/// RechnungenService) und landen sofort in der Kundenakte statt als Download hier.
[ApiController, Route("pdf"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class PdfController(PdfService pdf, VereinsdatenService vereinsdaten) : ControllerBase
{
    [HttpPost("liste")]
    public async Task Liste([FromBody] DruckeListeDto? dto)
    {

        var verein = await vereinsdaten.FuerDruck();
        // "gedrucktAm" ausdruecklich in Europe/Berlin, nicht ueber DateTime.UtcNow - die
        // Liste soll das Datum tragen, das der Drucker in seiner eigenen Zeitzone erwartet
        // (gleiche Ueberlegung wie Antwortfrist.cs).
        var jetztBerlin = Zeitzone.NachBerlin(DateTime.UtcNow);
        var bytes = pdf.RenderListe(new ListePdfData(verein, dto!.Titel!, dto.Spalten!, dto.Zeilen!, jetztBerlin));

        Response.ContentType = "application/pdf";
        Response.Headers.ContentDisposition = $"inline; filename=\"{Uri.EscapeDataString(dto.Titel!)}.pdf\"";
        await Response.Body.WriteAsync(bytes);
    }
}
