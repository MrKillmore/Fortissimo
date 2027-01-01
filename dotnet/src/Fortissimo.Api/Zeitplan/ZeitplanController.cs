using Fortissimo.Api.Common;
using Fortissimo.Shared;
using Fortissimo.Shared.Zeitplaene;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Fortissimo.Api.Zeitplan;

/// <summary>
/// Die Jobliste der Verwaltung: zeigt die zeitgesteuerten Läufe, ändert ihren Schalter und Takt und führt sie auf Wunsch sofort aus.
/// </summary>
/// <remarks>Nur der Administrator: Ein Lauf kann Post an alle Mitglieder verschicken.</remarks>
/// <param name="service">Der Service der Läufe.</param>
[ApiController, Route("zeitplan"), Authorize(Roles = Rollen.NurAdministrator)]
public sealed class ZeitplanController(ZeitplanService service) : ControllerBase
{
    /// <summary>Liefert alle Läufe mit ihrem wirksamen Stand.</summary>
    /// <returns>Eine Aufgabe, deren Ergebnis die Läufe enthält.</returns>
    [HttpGet]
    public Task<List<ZeitplanAufgabeDto>> Liste() => service.Liste(DateTime.UtcNow);

    /// <summary>Ändert Schalter und Takt eines Laufs.</summary>
    /// <param name="schluessel">Die Kennung des Laufs.</param>
    /// <param name="dto">Die gewünschten Werte.</param>
    /// <returns>Eine Aufgabe, deren Ergebnis den neuen Stand enthält.</returns>
    [HttpPut("{schluessel}")]
    public Task<ZeitplanAufgabeDto> Speichere(string schluessel, [FromBody] UpdateZeitplanDto? dto) =>
        service.Speichere(schluessel, dto ?? throw HttpFehler.Ungueltig("Der Rumpf fehlt."), DateTime.UtcNow);

    /// <summary>Führt einen Lauf sofort aus.</summary>
    /// <param name="schluessel">Die Kennung des Laufs.</param>
    /// <param name="ct">Ein Token zum Abbrechen.</param>
    /// <returns>Eine Aufgabe, deren Ergebnis das Ergebnis des Laufs enthält.</returns>
    [HttpPost("{schluessel}/ausfuehren")]
    public Task<LaufErgebnisDto> FuehreAus(string schluessel, CancellationToken ct) => service.FuehreAus(schluessel, ct);
}
