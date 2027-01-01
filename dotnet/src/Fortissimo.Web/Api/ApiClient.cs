using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Json;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Der typisierte Zugang zur API. Er nimmt und liefert genau die DTOs aus
/// `Fortissimo.Shared` - deshalb bricht ein umbenanntes Feld beim Uebersetzen statt zur
/// Laufzeit.

/// Der typisierte HTTP-Client der Oberflaeche. Jede oeffentliche Methode ist eine Zeile
/// Uebersetzung von einem Aufruf auf einen Endpunkt; die Fachbereiche liegen als
/// `Api.*.cs` daneben. Hier stehen nur die sechs Wege ans Backend, die sie alle nutzen.
public sealed partial class Api(HttpClient client)
{
    //
    // Jede Methode dieser Klasse ist eine Zeile Uebersetzung von einem Aufruf auf einen
    // Endpunkt. Das Muster darunter - Anfrage, `Pruefe`, Antwort lesen - stand vorher in
    // jeder der 115 Methoden erneut.
    //
    // Der Rumpf kommt als `object` herein: System.Text.Json serialisiert bei deklariertem
    // Typ `object` den LAUFZEITtyp, das JSON ist also dasselbe wie beim direkten Aufruf
    // mit dem konkreten DTO (nachgemessen).
    //
    // Sonderfaelle gehen hier NICHT durch und schreiben ihre Anfrage weiterhin selbst:
    // der Multipart-Upload, die fuenf Byte-/Stream-Antworten, die drei Endpunkte mit
    // 204-Behandlung ueber `LiesOderNichts` und der eine mit eigener Statuspruefung.

    /// GET, dessen Antwort als `T` erwartet wird.
    private async Task<T> Hole<T>(string pfad)
    {
        using var antwort = await client.GetAsync(pfad);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<T>(JsonVertrag.Optionen))!;
    }

    /// POST mit Rumpf, dessen Antwort als `T` erwartet wird.
    private async Task<T> Poste<T>(string pfad, object rumpf)
    {
        using var antwort = await client.PostAsJsonAsync(pfad, rumpf, JsonVertrag.Optionen);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<T>(JsonVertrag.Optionen))!;
    }

    /// POST mit Rumpf ohne Antwortkoerper.
    private async Task Poste(string pfad, object rumpf)
    {
        using var antwort = await client.PostAsJsonAsync(pfad, rumpf, JsonVertrag.Optionen);
        await Pruefe(antwort);
    }

    /// PATCH mit Rumpf, dessen Antwort als `T` erwartet wird.
    private async Task<T> Aendere<T>(string pfad, object rumpf)
    {
        using var antwort = await client.PatchAsJsonAsync(pfad, rumpf, JsonVertrag.Optionen);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<T>(JsonVertrag.Optionen))!;
    }

    /// PATCH mit Rumpf ohne Antwortkoerper.
    private async Task Aendere(string pfad, object rumpf)
    {
        using var antwort = await client.PatchAsJsonAsync(pfad, rumpf, JsonVertrag.Optionen);
        await Pruefe(antwort);
    }

    /// DELETE ohne Antwortkoerper.
    private async Task Entferne(string pfad)
    {
        using var antwort = await client.DeleteAsync(pfad);
        await Pruefe(antwort);
    }

    internal static async Task Pruefe(HttpResponseMessage antwort)
    {
        if (!antwort.IsSuccessStatusCode) throw await ApiFehler.Lies(antwort);
    }

    /// Fuer Endpunkte, die auch mit "nichts" antworten duerfen (204) - etwa GET mein/proben
    /// ohne Probenreihe.
    internal static async Task<T?> LiesOderNichts<T>(HttpResponseMessage antwort)
    {
        await Pruefe(antwort);
        if (antwort.StatusCode == HttpStatusCode.NoContent) return default;
        return await antwort.Content.ReadFromJsonAsync<T>(JsonVertrag.Optionen);
    }
}
