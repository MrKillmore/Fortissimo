using Fortissimo.Api.Dateianhaenge;
using System.Globalization;
using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Termine;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Termine;

[ApiController, Route("termine"), Authorize(Roles = Rollen.Verwaltend)]
public sealed class TermineController(
    TermineService service,
    TerminPruefungService pruefung,
    TerminAbschlussService abschluss,
    TerminLoeschService loeschen,
    VorabbenachrichtigungService vorab, DateianhaengeService dateien) : ControllerBase
{
    // Mit ?jahr=2026 nur dieses Jahr - sonst gehen ueber tausend Termine ueber die
    // Leitung. Ohne den Parameter weiterhin alle (Umschalter auf die Tabelle, Suche).
    // Rueckgabeform ist IActionResult statt eines gemeinsamen DTOs: die beiden Zweige
    // liefern unterschiedliche Formen (TerminMitZusagenDto bzw. TerminMitVorgaengenDto).
    [HttpGet]
    public async Task<IActionResult> FindAll([FromQuery] string? jahr)
    {
        if (jahr is not null && double.TryParse(jahr, NumberStyles.Float, CultureInfo.InvariantCulture, out var zahl)
            && !double.IsNaN(zahl) && !double.IsInfinity(zahl) && zahl == Math.Floor(zahl))
            return Ok(await service.FindByJahr((int)zahl));
        return Ok(await service.FindAll());
    }

    /// <summary>
    /// Liefert die vergangenen Termine seit dem Jahr 2000, die noch nicht abgeschlossen sind, samt den Gründen.
    /// </summary>
    /// <returns>Eine Task mit den auffälligen Terminen, neueste zuerst.</returns>
    [HttpGet("pruefung")]
    public Task<List<TerminPruefungDto>> Pruefung() => pruefung.Liste(DateTime.UtcNow);

    /// <summary>
    /// Setzt die genannten Termine von Hand auf „abgeschlossen“; stornierte Termine bleiben unberührt.
    /// </summary>
    /// <param name="dto">Die Ids der Termine.</param>
    /// <returns>Eine Task mit der Antwort 200 und der Zahl der abgeschlossenen Termine.</returns>
    [HttpPost("abschliessen")]
    public async Task<IActionResult> Abschliessen([FromBody] TermineAbschliessenDto? dto)
    {
        if (dto?.Ids is not { Count: > 0 } ids) throw HttpFehler.Ungueltig("Es wurden keine Termine genannt.");
        return Ok(new { abgeschlossen = await abschluss.SchliesseAb(ids) });
    }

    [HttpGet("jahre")]
    public Task<List<int>> GetJahre() => service.GetJahre();

    [HttpGet("{id:int}")]
    public Task<TerminDto> FindOne(int id) => service.FindById(id);

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTerminDto? dto) =>
        StatusCode(201, await service.Create(dto!));

    /// Legt denselben Termin ein Jahr spaeter noch einmal an - als Vorschlag. Kein Rumpf:
    /// Was uebernommen wird, entscheidet der Server (siehe TermineService.Kopiere), nicht
    /// der Aufrufer. 201 mit dem neuen Termin, damit die Oberflaeche ihn gleich oeffnen
    /// kann.
    [HttpPost("{id:int}/kopie")]
    public async Task<IActionResult> Kopiere(int id) => StatusCode(201, await service.Kopiere(id));

    [HttpPatch("{id:int}")]
    public Task<TerminDto> Update(int id, [FromBody] UpdateTerminDto? dto) =>
        service.Update(id, dto!);

    /// Soll und Ist der Besetzung eines Termins - siehe TermineService.GetBesetzung.
    [HttpGet("{id:int}/besetzung")]
    public Task<TerminBesetzungDto> GetBesetzung(int id) => service.GetBesetzung(id);

    [HttpGet("{id:int}/anwesenheit")]
    public Task<List<int>> GetAnwesenheit(int id) => service.GetAnwesenheit(id);

    [HttpPut("{id:int}/anwesenheit")]
    public async Task<object> SetAnwesenheit(int id, [FromBody] SetAnwesenheitDto? dto)
    {
        await service.SetAnwesenheit(id, dto!.MitgliedIds);
        return new { success = true };
    }

    /// Was beim Loeschen mit verschwindet und ob es ueberhaupt erlaubt ist - die Grundlage der
    /// Rueckfrage in der Oberflaeche. Siehe TerminLoeschService.
    [HttpGet("{id:int}/loeschvorschau")]
    public Task<TerminLoeschVorschauDto> LoeschVorschau(int id) => loeschen.Vorschau(id);

    /// Loescht den Termin samt abhaengigen Daten. 409, wenn eine Rechnung daran haengt oder
    /// er abgeschlossen ist.
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await dateien.VerlangeRechtAnVereinsdateien(await loeschen.DateiIds(id), null, User.IsInRole(Rollen.NurAdministrator));
        await loeschen.Loesche(id, User.Nutzlast().Email);
        return NoContent();
    }

    /// Zeigt Empfaengerzahl, Betreff und Text der Vorabbenachrichtigung, ohne zu senden.
    [HttpPost("{id:int}/vorabbenachrichtigung/vorschau")]
    public Task<VorabbenachrichtigungVorschauDto> VorabVorschau(int id, [FromBody] VorabbenachrichtigungDto? dto) =>
        vorab.Vorschau(id, dto?.Vortext);

    /// Schickt die Vorabbenachrichtigung an alle Mitglieder mit einer Zusage an diesem Termin.
    [HttpPost("{id:int}/vorabbenachrichtigung")]
    public Task<VorabbenachrichtigungErgebnisDto> VorabSenden(int id, [FromBody] VorabbenachrichtigungDto? dto) =>
        vorab.Sende(id, dto?.Vortext, User.Nutzlast().Sub);

    [HttpPut("{id:int}/anwesenheit/{mitgliedId:int}")]
    public async Task<object> SetEinzelAnwesenheit(int id, int mitgliedId, [FromBody] SetEinzelAnwesenheitDto? dto)
    {
        await service.SetEinzelAnwesenheit(id, mitgliedId, dto!.Anwesend!.Value);
        return new { success = true };
    }
}
