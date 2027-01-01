using Fortissimo.Api.Common;
using Fortissimo.Shared.Dateien;
using Fortissimo.Shared;
using Fortissimo.Shared.Dateianhaenge;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Dateianhaenge;

[ApiController, Route("dateianhaenge"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class DateianhaengeController(DateianhaengeService service) : ControllerBase
{
    [HttpGet]
    public Task<List<DateianhangDto>> List([FromQuery] ListDateianhaengeQueryDto filter) => service.List(filter);

    [HttpPost]
    public async Task<IActionResult> Upload([FromForm] IFormFile? datei, [FromForm] CreateDateianhangDto dto)
    {
        if (datei is null) throw HttpFehler.Ungueltig("Keine Datei übermittelt");
        await Pruefe([], dto.EntityType);
        var benutzer = User.Nutzlast();
        return StatusCode(201, await service.Upload(datei, dto, benutzer.Sub));
    }

    /// Ein einzelner Anhang. Gebraucht von Vorgaengen, die sich ihre Datei ueber
    /// dateianhangId merken - Spielauftrag und Rechnung -, seit deren PDFs in der
    /// Kundenakte liegen und nicht mehr ueber entityType auffindbar sind.
    [HttpGet("{id:int}")]
    public Task<DateianhangDto> FindOne(int id) => service.FindById(id);

    [HttpGet("{id:int}/download")]
    public async Task Download(int id)
    {
        var anhang = await service.FindById(id);
        Response.ContentType = anhang.MimeType;
        // Fehlt dem Anzeigenamen die Endung, kommt sie aus dem MIME-Typ - sonst laedt der
        // Benutzer eine Datei herunter, die sein Rechner keinem Programm zuordnen kann.
        var name = Dateinamen.ZumHerunterladen(anhang.Dateiname, anhang.MimeType);
        Response.Headers.ContentDisposition = $"attachment; filename=\"{Uri.EscapeDataString(name)}\"";
        await service.Herunterladen(anhang.StorageKey, Response.Body);
    }

    /// Pflegt Name und Kategorie. Die Datei selbst wird dabei nicht ersetzt - dafuer
    /// gaebe es einen neuen Upload.
    [HttpPatch("{id:int}")]
    public async Task<DateianhangDto> Update(int id, [FromBody] UpdateDateianhangDto? dto)
    {
        await Pruefe([id]);
        return await service.Update(id, dto!);
    }

    /// Setzt bei mehreren Anhaengen dieselbe Kategorie - der Sammelvorgang hinter der
    /// Mehrfachauswahl im Dateibrowser.
    ///
    /// **Die Route steht VOR `{id:int}`?** Nein, und sie muss es auch nicht: "kategorie"
    /// passt nicht auf die Einschraenkung `:int`, die Wegwahl geht also ohnehin nur auf
    /// diese Methode. Ohne das `:int` waere die Reihenfolge entscheidend.
    [HttpPatch("kategorie")]
    public async Task<SammelErgebnisDto> SetzeKategorie([FromBody] SammelKategorieDto? dto)
    {
        await Pruefe(dto!.Ids);
        return await service.SetzeKategorie(dto);
    }

    /// Loescht mehrere Anhaenge in einem Vorgang. **POST statt DELETE**, weil die Id-Liste
    /// im Rumpf steht - siehe `SammelLoeschenDto`.
    [HttpPost("loeschen")]
    public async Task<SammelErgebnisDto> LoescheMehrere([FromBody] SammelLoeschenDto? dto)
    {
        await Pruefe(dto!.Ids);
        return await service.LoescheMehrere(dto);
    }

    /// Haengt eine schon abgelegte Datei zusaetzlich an einen weiteren Datensatz. Gibt den
    /// ganzen Anhang samt aktualisierter Verknuepfungsliste zurueck, damit die Oberflaeche
    /// nicht nachladen muss.
    [HttpPost("{id:int}/verknuepfungen")]
    public async Task<IActionResult> Verknuepfe(int id, [FromBody] CreateVerknuepfungDto? dto)
    {
        await Pruefe([id], dto!.EntityType);
        return StatusCode(201, await service.Verknuepfe(id, dto));
    }

    /// Loest eine einzelne Verknuepfung. **Die Datei bleibt** - auch wenn es ihre letzte
    /// war; sie liegt dann im freien Ablagebereich. Zum Loeschen gibt es DELETE auf den
    /// Anhang selbst.
    [HttpDelete("{id:int}/verknuepfungen/{verknuepfungId:int}")]
    public async Task<DateianhangDto> Loese(int id, int verknuepfungId)
    {
        await Pruefe([id]);
        return await service.Loese(id, verknuepfungId);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await Pruefe([id]);
        await service.Delete(id);
        return NoContent();
    }

    /// <summary>Applies the protection of the club files to the current user.</summary>
    /// <param name="ids">The attachments that are about to be changed.</param>
    /// <param name="zielEntityType">The entity type that a file is about to be linked to, if any.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private Task Pruefe(IReadOnlyCollection<int> ids, string? zielEntityType = null) =>
        service.VerlangeRechtAnVereinsdateien(ids, zielEntityType, User.IsInRole(Rollen.NurAdministrator));
}
