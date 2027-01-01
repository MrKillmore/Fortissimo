using Fortissimo.Shared;
using Fortissimo.Shared.Protokoll;

namespace Fortissimo.Api.Protokoll;

public interface IProtokoll
{
    Task Info(ProtokollBereich bereich, string text, string? details = null, string? benutzer = null);
    Task Warnung(ProtokollBereich bereich, string text, string? details = null, string? benutzer = null);
    Task Fehler(ProtokollBereich bereich, string text, string? details = null, string? benutzer = null);
    Task<List<ProtokollEintragDto>> Liste(ProtokollFilterDto filter);
    Task<BereinigungsErgebnis> Bereinige(DateTime jetzt, string? benutzer);
}
