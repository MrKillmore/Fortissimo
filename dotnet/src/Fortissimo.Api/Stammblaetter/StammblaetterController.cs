using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Stammblaetter;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Stammblaetter;

/// <summary>
/// Stammblätter als PDF - ein Blatt je Datensatz, in einem Dokument.
///
/// **POST, nicht GET**, obwohl nichts verändert wird: Gedruckt wird für einen, für eine
/// Auswahl oder für alle, und eine Auswahl von 105 Mitgliedern gehört nicht in eine
/// Adresszeile. Dieselbe Überlegung wie bei `POST /pdf/liste`.
/// </summary>
[ApiController, Route("stammblaetter")]
[Authorize(Roles = Rollen.Verwaltend)]
public sealed class StammblaetterController(StammblaetterService service) : ControllerBase
{
    [HttpPost("mitglieder")]
    public async Task<IActionResult> Mitglieder([FromBody] StammblattAnfrageDto? dto)
    {
        var ids = Geprueft(dto);
        return File(await service.MitgliederStammblaetter(ids), "application/pdf");
    }

    [HttpPost("kunden")]
    public async Task<IActionResult> Kunden([FromBody] StammblattAnfrageDto? dto)
    {
        var ids = Geprueft(dto);
        return File(await service.KundenStammblaetter(ids), "application/pdf");
    }

    /// <summary>
    /// Eine Obergrenze, damit nicht versehentlich ein Buch entsteht: Wer „alle" wählt,
    /// bekommt bei 105 Mitgliedern 105 Seiten - das ist gewollt. Bei einigen tausend wäre
    /// es weder gewollt noch beherrschbar, und der Server arbeitete minutenlang an etwas,
    /// das niemand haben wollte.
    /// </summary>
    public const int Hoechstzahl = 500;

    private static List<int> Geprueft(StammblattAnfrageDto? dto)
    {
        // Doppelte Ids fallen heraus: Sie ergäben dasselbe Blatt zweimal.
        var ids = dto?.Ids?.Distinct().ToList() ?? [];
        if (ids.Count == 0) throw HttpFehler.Ungueltig("Keine Datensätze zum Drucken angegeben");
        if (ids.Count > Hoechstzahl)
            throw HttpFehler.Ungueltig($"Es lassen sich höchstens {Hoechstzahl} Stammblätter auf einmal drucken (angefragt: {ids.Count})");
        return ids;
    }
}
