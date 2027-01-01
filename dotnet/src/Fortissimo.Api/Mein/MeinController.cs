using Fortissimo.Api.Common;
using Fortissimo.Api.Pdf;
using Fortissimo.Api.Vereinsdaten;
using Fortissimo.Shared.Dateien;
using Fortissimo.Shared.Mein;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Mein;

/// Der eigene Bereich eines angemeldeten Mitglieds.
///
/// Bewusst **ohne** Rollen-Einschraenkung (nur `[Authorize]`): jede Rolle darf hierher,
/// denn jeder angemeldete Benutzer soll sein eigenes Profil, seine eigenen Termine und
/// sein Postfach sehen koennen. Wer keinem Mitglied zugeordnet ist, bekommt von
/// MeinService ein 404 - das ist die eigentliche Schranke, keine Rolle.
///
/// Jeder Endpunkt leitet das Mitglied ausschliesslich aus `User.Nutzlast().Sub` ab, nie
/// aus einem URL-Parameter.
[ApiController, Route("mein"), Authorize]
public sealed class MeinController(MeinService service, PdfService pdf, VereinsdatenService vereinsdaten) : ControllerBase
{
    [HttpGet("profil")]
    public Task<MeinProfilDto> GetProfil() => service.GetProfil(User.Nutzlast().Sub);

    [HttpPatch("profil")]
    public Task<MeinProfilDto> UpdateProfil([FromBody] UpdateProfilDto? dto) =>
        service.UpdateProfil(User.Nutzlast().Sub, dto!);

    [HttpGet("termine")]
    public Task<List<MeinTerminDto>> GetTermine() => service.GetTermine(User.Nutzlast().Sub);

    [HttpPatch("zusagen/{id:int}")]
    public async Task<IActionResult> SetzeZusage(int id, [FromBody] UpdateMeineZusageDto? dto) =>
        Ok(await service.SetzeZusage(User.Nutzlast().Sub, id, dto!.Status!.Value));

    /// **Eine Liste, seit ein Mitglied in mehreren Reihen proben kann** (2026-09-15). Wer in
    /// keiner Reihe ist, bekommt damit `[]` und eine 200 statt der frueheren 204: Das
    /// fruehere `null` wurde von ASP.NET Cores HttpNoContentOutputFormatter grundsaetzlich
    /// zu 204 gemacht, eine leere Liste ist dagegen ein gewoehnlicher Rumpf.
    [HttpGet("proben")]
    public Task<List<MeineProbenDto>> GetProben() => service.GetProben(User.Nutzlast().Sub);

    /// Die eigene Terminliste als PDF – dieselben Termine wie <c>GET mein/termine</c>. Die
    /// Zeilen entstehen hier aus den Daten des angemeldeten Mitglieds; der allgemeine
    /// Listendruck (<c>POST pdf/liste</c>) ist der Verwaltung vorbehalten.
    [HttpGet("termine/liste")]
    public async Task GetTerminliste()
    {
        var termine = await service.GetTermine(User.Nutzlast().Sub);
        var verein = await vereinsdaten.FuerDruck();
        var bytes = pdf.RenderListe(new ListePdfData(
            verein, MeinTerminliste.Titel, MeinTerminliste.Spalten(termine), [.. MeinTerminliste.Zeilen(termine)],
            Zeitzone.NachBerlin(DateTime.UtcNow)));

        Response.ContentType = "application/pdf";
        Response.Headers.ContentDisposition = $"inline; filename=\"{Uri.EscapeDataString(MeinTerminliste.Titel)}.pdf\"";
        await Response.Body.WriteAsync(bytes);
    }

    [HttpGet("termine/{zusageId:int}/kalender")]
    public async Task GetTerminKalender(int zusageId)
    {
        var ics = await service.GetTerminKalender(User.Nutzlast().Sub, zusageId);
        Response.ContentType = "text/calendar; charset=utf-8";
        Response.Headers.ContentDisposition = $"attachment; filename=\"termin-{zusageId}.ics\"";
        await Response.WriteAsync(ics);
    }

    [HttpGet("verzeichnis")]
    public Task<List<MeinVerzeichnisEintragDto>> GetVerzeichnis() => service.GetVerzeichnis();

    [HttpPost("nachrichten")]
    public async Task<IActionResult> SendeNachricht([FromBody] CreateMeineNachrichtDto? dto)
    {
        // 201 Created statt 200: Der Aufruf legt eine Nachricht an.
        return StatusCode(201, await service.SendeNachricht(User.Nutzlast().Sub, dto!));
    }

    [HttpGet("nachrichten")]
    public Task<List<MeineNachrichtDto>> GetNachrichten() => service.GetNachrichten(User.Nutzlast().Sub);

    // --- Das Notenarchiv, lesend ---
    //
    // Nur GET. Hochladen, Ändern und Löschen gibt es hier nicht und soll es nicht geben
    // (Nutzer am 2026-09-19: "allerdings dürfen die nichts hochladen") - dafür bleibt
    // `/musikstuecke` und `/dateianhaenge` der Verwaltung vorbehalten.

    [HttpGet("noten")]
    public Task<List<MeinMusikstueckDto>> GetNoten() => service.GetNoten();

    /// Lädt eine Notendatei herunter. Die Prüfung, ob die Id überhaupt zu einer NOTE gehört,
    /// steckt in `NotendateiZumLesen` - ohne sie wäre dieser Endpunkt ein Weg an der
    /// Dateiverwaltung vorbei.
    [HttpGet("noten/dateien/{dateiId:int}")]
    public async Task NotendateiHerunterladen(int dateiId)
    {
        var (schluessel, dateiname, mimeType) = await service.NotendateiZumLesen(dateiId);
        Response.ContentType = mimeType;
        var name = Dateinamen.ZumHerunterladen(dateiname, mimeType);
        Response.Headers.ContentDisposition = $"attachment; filename=\"{Uri.EscapeDataString(name)}\"";
        await service.LadeNotendatei(schluessel, Response.Body);
    }
}
