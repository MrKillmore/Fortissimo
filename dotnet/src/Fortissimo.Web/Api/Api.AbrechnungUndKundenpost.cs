using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Kundenpost;
using Fortissimo.Shared.Rechnungen;
using Fortissimo.Shared.Spielauftraege;
using Fortissimo.Shared.Zusagen;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Abrechnung und Kundenpost - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    /// **Alle** Rechnungen, weil es keinen Endpunkt `termine/{id}/rechnung` zum Lesen gibt -
    /// die Seite sucht die ihre selbst heraus. Die Antwort ist
    /// `RechnungMitTerminDto` (mit Termin-Eckdaten); Create und Update liefern dagegen
    /// `RechnungDto` OHNE `termin`.
    public Task<List<RechnungMitTerminDto>> Rechnungen() => Hole<List<RechnungMitTerminDto>>("rechnungen");

    /// Erzeugt Rechnung UND PDF; das PDF landet in der KUNDENakte. Kein Rumpf.
    /// Der Server lehnt ab, wenn der Termin keinen Preis (oder Preis 0) oder keinen Kunden
    /// hat oder schon eine Rechnung existiert - jedes Mal mit einer deutschen Klartext-
    /// meldung, die `ApiFehler.Message` durchreicht.
    public async Task<RechnungDto> RechnungErzeugen(int terminId)
    {
        using var antwort = await client.PostAsync($"termine/{terminId}/rechnung", null);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<RechnungDto>(JsonVertrag.Optionen))!;
    }

    public Task<RechnungDto> RechnungAendern(int id, UpdateRechnungDto dto) =>
        Aendere<RechnungDto>($"rechnungen/{id}", dto);

    /// Loescht die Rechnung samt dem erzeugten PDF - beides gehoert zusammen. Erst danach
    /// laesst sich am Termin eine neue erzeugen, denn je Termin ist nur eine moeglich.
    public Task RechnungLoeschen(int id) => Entferne($"rechnungen/{id}");

    /// Dasselbe fuer den Spielauftrag.
    public Task SpielauftragLoeschen(int id) => Entferne($"spielauftraege/{id}");

    public Task<List<SpielauftragMitTerminDto>> Spielauftraege() =>
        Hole<List<SpielauftragMitTerminDto>>("spielauftraege");

    public async Task<SpielauftragDto> SpielauftragErzeugen(int terminId)
    {
        using var antwort = await client.PostAsync($"termine/{terminId}/spielauftrag", null);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<SpielauftragDto>(JsonVertrag.Optionen))!;
    }

    /// UpdateSpielauftragDto ist kein Feld&lt;T&gt;-DTO: Status ist bei jedem Aufruf Pflicht,
    /// genau wie bei UpdateZusageDto.
    public Task<SpielauftragDto> SpielauftragStatusSetzen(int id, SpielauftragStatus status) =>
        Aendere<SpielauftragDto>($"spielauftraege/{id}", new UpdateSpielauftragDto { Status = status });

    /// Der Einzelanhang. Die PDFs von Rechnung und Spielauftrag liegen in der KUNDENakte,
    /// nicht am Termin - die Oberflaeche findet sie also nur ueber die gemerkte
    /// `dateianhangId`, nicht ueber eine Liste am Termin.
    public Task<DateianhangDto> Dateianhang(int id) => Hole<DateianhangDto>($"dateianhaenge/{id}");

    /// Der Entwurf kommt vom SERVER, damit die Formulierung an einer Stelle liegt und
    /// geprueft werden kann. Schlaegt er fehl, traegt die Meldung den Grund - etwa "Beim
    /// Kunden ... ist keine E-Mail-Adresse hinterlegt". Sie ist hilfreicher als ein
    /// allgemeines "hat nicht geklappt" und wird deshalb durchgereicht.
    public Task<MailentwurfDto> Mailentwurf(Kundenpostart art, int id) =>
        Hole<MailentwurfDto>($"{Pfad(art)}/{id}/mailentwurf");

    /// Antwortet mit 204 - es gibt nichts zu lesen. Das PDF haengt der Server selbst an.
    public Task KundenpostSenden(Kundenpostart art, int id, string betreff, string text) =>
        Poste($"{Pfad(art)}/{id}/senden", new SendeKundenpostDto { Betreff = betreff, Text = text });
}
