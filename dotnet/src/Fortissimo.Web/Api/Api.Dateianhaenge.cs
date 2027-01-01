using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Dateianhaenge - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    /// Die Dateianhaenge zu einer Entitaet - oder, mit `nurFreie`, die ohne Entitaetsbezug.
    public async Task<List<DateianhangDto>> Dateianhaenge(string? entityType, int? entityId, bool nurFreie = false)
    {
        var teile = new List<string>();
        if (nurFreie) teile.Add("nurFreie=true");
        if (entityType is not null) teile.Add($"entityType={Uri.EscapeDataString(entityType)}");
        if (entityId is { } id) teile.Add($"entityId={id}");
        using var antwort = await client.GetAsync($"dateianhaenge{(teile.Count == 0 ? "" : "?" + string.Join('&', teile))}");
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<List<DateianhangDto>>(JsonVertrag.Optionen))!;
    }

    /// Multipart, kein JSON: Der Endpunkt bindet ueber [FromForm]
    /// (DateianhaengeController.Upload). Die Feldnamen sind die des DTO in Kleinschreibung.
    public async Task<DateianhangDto> DateianhangHochladen(Stream inhalt, string dateiname, string mimeTyp,
        int kategorieId, string? entityType, int? entityId)
    {
        using var rumpf = new MultipartFormDataContent();
        var datei = new StreamContent(inhalt);
        datei.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mimeTyp);
        rumpf.Add(datei, "datei", dateiname);
        rumpf.Add(new StringContent(kategorieId.ToString()), "kategorieId");
        if (entityType is not null) rumpf.Add(new StringContent(entityType), "entityType");
        if (entityId is { } id) rumpf.Add(new StringContent(id.ToString()), "entityId");
        using var antwort = await client.PostAsync("dateianhaenge", rumpf);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<DateianhangDto>(JsonVertrag.Optionen))!;
    }

    /// Der Endpunkt streamt die Datei aus dem Objektspeicher - kein JSON, deshalb
    /// ReadAsByteArrayAsync wie bei TerminKalender.
    public async Task<byte[]> DateianhangInhalt(int id)
    {
        using var antwort = await client.GetAsync($"dateianhaenge/{id}/download");
        await Pruefe(antwort);
        return await antwort.Content.ReadAsByteArrayAsync();
    }

    /// Pflegt Name und Kategorie eines abgelegten Anhangs. Die Datei selbst bleibt - fuer
    /// eine neue Fassung gibt es den Upload.
    public Task<DateianhangDto> DateianhangAendern(int id, UpdateDateianhangDto dto) =>
        Aendere<DateianhangDto>($"dateianhaenge/{id}", dto);

    public Task DateianhangLoeschen(int id) => Entferne($"dateianhaenge/{id}");

    /// Setzt bei mehreren Anhaengen dieselbe Kategorie - EIN Aufruf statt n, damit im
    /// Ereignisprotokoll ein Vorgang steht und nicht vierzig Einzelanfragen.
    public Task<SammelErgebnisDto> DateianhaengeKategorieSetzen(IEnumerable<int> ids, int kategorieId) =>
        Aendere<SammelErgebnisDto>("dateianhaenge/kategorie",
            new SammelKategorieDto { Ids = [.. ids], KategorieId = kategorieId });

    /// Loescht mehrere Anhaenge in einem Vorgang. Alles oder nichts: Ist eine Id unbekannt,
    /// faellt keine einzige Datei.
    public Task<SammelErgebnisDto> DateianhaengeLoeschen(IEnumerable<int> ids) =>
        Poste<SammelErgebnisDto>("dateianhaenge/loeschen", new SammelLoeschenDto { Ids = [.. ids] });

    /// Haengt eine schon abgelegte Datei zusaetzlich an einen weiteren Datensatz. Gibt den
    /// Anhang mit der aktualisierten Verknuepfungsliste zurueck - kein Nachladen noetig.
    public async Task<DateianhangDto> DateianhangVerknuepfen(int id, string entityType, int entityId)
    {
        using var antwort = await client.PostAsJsonAsync($"dateianhaenge/{id}/verknuepfungen",
            new CreateVerknuepfungDto { EntityType = entityType, EntityId = entityId }, JsonVertrag.Optionen);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<DateianhangDto>(JsonVertrag.Optionen))!;
    }

    /// Loest eine einzelne Verknuepfung. **Die Datei bleibt** - war es die letzte, liegt sie
    /// danach im freien Ablagebereich.
    public async Task<DateianhangDto> DateianhangVerknuepfungLoesen(int id, int verknuepfungId)
    {
        using var antwort = await client.DeleteAsync($"dateianhaenge/{id}/verknuepfungen/{verknuepfungId}");
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<DateianhangDto>(JsonVertrag.Optionen))!;
    }
}
