using Fortissimo.Api.Protokoll;
using Fortissimo.Shared;
using Fortissimo.Shared.Protokoll;

namespace Fortissimo.Api.Tests.Infrastruktur;

/// `IProtokoll` fuer Dienste, die direkt (ohne `ApiFabrik`/DI-Host) konstruiert
/// werden - etwa `PushDienst` in `PushDienstTests`. Sammelt jede Stufe in einer
/// eigenen Liste statt in einer Datenbank.
public sealed class ProtokollFake : IProtokoll
{
    public List<(ProtokollBereich Bereich, string Text, string? Details, string? Benutzer)> Infos { get; } = [];
    public List<(ProtokollBereich Bereich, string Text, string? Details, string? Benutzer)> Warnungen { get; } = [];
    public List<(ProtokollBereich Bereich, string Text, string? Details, string? Benutzer)> Fehler { get; } = [];

    /// Wenn gesetzt, werfen Info/Warnung/Fehler diese Ausnahme statt den Eintrag zu
    /// sammeln - fuer Tests, die pruefen, dass ein kaputtes Protokoll die umgebende
    /// Operation (Mail-Versand, Push-Zustellung) nicht stoert.
    public Exception? WirftBeiSchreiben { get; set; }

    public Task Info(ProtokollBereich bereich, string text, string? details = null, string? benutzer = null)
    { if (WirftBeiSchreiben is { } f) throw f; Infos.Add((bereich, text, details, benutzer)); return Task.CompletedTask; }

    public Task Warnung(ProtokollBereich bereich, string text, string? details = null, string? benutzer = null)
    { if (WirftBeiSchreiben is { } f) throw f; Warnungen.Add((bereich, text, details, benutzer)); return Task.CompletedTask; }

    Task IProtokoll.Fehler(ProtokollBereich bereich, string text, string? details, string? benutzer)
    { if (WirftBeiSchreiben is { } f) throw f; Fehler.Add((bereich, text, details, benutzer)); return Task.CompletedTask; }

    public Task<List<ProtokollEintragDto>> Liste(ProtokollFilterDto filter) => Task.FromResult(new List<ProtokollEintragDto>());
    public Task<BereinigungsErgebnis> Bereinige(DateTime jetzt, string? benutzer) => Task.FromResult(new BereinigungsErgebnis(0));
}
