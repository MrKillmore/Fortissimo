using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Nachrichten;
using Fortissimo.Shared.Protokoll;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Nachrichten - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    /// Alle versendeten Nachrichten, neueste zuerst (NachrichtenService sortiert).
    /// Jede traegt ihre Empfaenger UND ihr Zustellprotokoll mit - die Listenseite zeigt
    /// daraus zwei Zahlen, und ein eigener Zaehl-Endpunkt existiert nicht.
    public Task<List<NachrichtDto>> Nachrichten() => Hole<List<NachrichtDto>>("nachrichten");

    public Task<NachrichtDto> Nachricht(int id) => Hole<NachrichtDto>($"nachrichten/{id}");

    /// Heisst NICHT `NachrichtAnlegen`: Das Anlegen ist hier der Versand, und der Server
    /// beginnt ihn, sobald er geantwortet hat. Die zurueckgegebene Nachricht traegt
    /// deshalb meist noch KEINE Zustellungen - wer den Fortschritt sehen will, fragt
    /// `Nachricht(id)` nach (siehe Seiten/Verwaltung/NachrichtDetail).
    public Task<NachrichtDto> NachrichtVerschicken(CreateNachrichtDto dto) =>
        Poste<NachrichtDto>("nachrichten", dto);

    /// Entfernt alle Nachrichten aelter als drei Monate samt Zustellprotokoll - auch aus
    /// den Postfaechern der Mitglieder. Kein Rumpf, deshalb `PostAsync(..., null)`.
    /// `BereinigungsErgebnis` liegt in Fortissimo.Shared.PROTOKOLL, nicht in .Nachrichten -
    /// derselbe Record wie bei ProtokollBereinigen.
    public async Task<BereinigungsErgebnis> NachrichtenBereinigen()
    {
        using var antwort = await client.PostAsync("nachrichten/bereinigen", null);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<BereinigungsErgebnis>(JsonVertrag.Optionen))!;
    }

    /// Stoesst die fehlgeschlagenen Zustellungen erneut an.
    ///
    /// **Antwortet 202 Accepted mit LEEREM Rumpf** (`return Accepted();` im Controller) -
    /// ein `ReadFromJsonAsync` darauf wuerde werfen. Der Server lehnt mit 409 ab, wenn
    /// derselbe Versand noch laeuft ("Der Versand dieser Nachricht läuft bereits"); die
    /// Meldung reicht `ApiFehler.Message` durch.
    public async Task NachrichtErneutSenden(int id)
    {
        using var antwort = await client.PostAsync($"nachrichten/{id}/erneut-senden", null);
        await Pruefe(antwort);
    }
}
