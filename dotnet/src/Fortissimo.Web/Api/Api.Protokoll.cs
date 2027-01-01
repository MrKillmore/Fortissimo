using System.Net.Http.Json;
using System.Net;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Protokoll;
using Fortissimo.Shared;
using Fortissimo.Web.Common;

namespace Fortissimo.Web.Api;

/// Protokoll - Teil von `Api`, siehe ApiClient.cs.
public sealed partial class Api
{
    public async Task<List<ProtokollEintragDto>> Protokoll(ProtokollStufe? stufe, ProtokollBereich? bereich, string? suche, int limit)
    {
        var teile = new List<string> { $"limit={limit}" };
        if (stufe is { } s) teile.Add($"stufe={s}");
        if (bereich is { } b) teile.Add($"bereich={b}");
        // EscapeDataString ist nicht schmueckend: Ein "&" oder "+" im Suchtext zerrisse
        // sonst die Abfrage. Leerraum allein ist keine Suche - sonst schickte ein
        // versehentliches Leerzeichen den Filter "suche= " an den Server.
        if (!string.IsNullOrWhiteSpace(suche)) teile.Add($"suche={Uri.EscapeDataString(suche.Trim())}");
        using var antwort = await client.GetAsync($"protokoll?{string.Join('&', teile)}");
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<List<ProtokollEintragDto>>(JsonVertrag.Optionen))!;
    }

    /// Entfernt abgelaufene Eintraege (Hinweise nach 90 Tagen, Warnungen und Fehler nach
    /// einem Jahr). Kein Rumpf, deshalb `PostAsync(..., null)`.
    public async Task<BereinigungsErgebnis> ProtokollBereinigen()
    {
        using var antwort = await client.PostAsync("protokoll/bereinigen", null);
        await Pruefe(antwort);
        return (await antwort.Content.ReadFromJsonAsync<BereinigungsErgebnis>(JsonVertrag.Optionen))!;
    }
}
