using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Fortissimo.Shared.Json;

/// Die JSON-Regeln, an die sich beide Seiten der Leitung halten muessen. Sie stehen im
/// Shared-Projekt, weil die Oberflaeche das API-Projekt nicht referenzieren kann und zwei
/// Kopien derselben Regeln auseinanderlaufen. Was nur ASP.NET betrifft
/// (Validierungsantwort, Uploadgrenze), bleibt im API-Projekt.
public static class JsonVertrag
{
    public static readonly JsonSerializerOptions Optionen = Anwenden(new JsonSerializerOptions(JsonSerializerDefaults.Web));

    public static JsonSerializerOptions Anwenden(JsonSerializerOptions o)
    {
        o.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        o.DefaultIgnoreCondition = JsonIgnoreCondition.Never;          // null steht im JSON, statt zu fehlen
        o.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow; // unbekanntes Feld ist ein Fehler
        o.Converters.Add(new JsonStringEnumConverter());
        o.Converters.Add(new FeldKonverterFabrik());
        // altId geht immer als Zeichenkette ueber die Leitung, ohne dass jedes DTO ein
        // Attribut braucht. Deckt nur `long?` ab: jede BigInt-Spalte (altId in
        // Mitglied/Kunde/Musikstueck/Termin) ist nullable, Primaerschluessel sind
        // durchgehend `int` - ein nicht-nullbares `long` gibt es nicht.
        o.Converters.Add(new LongAlsZeichenkette());
        // Feld<T> darf beim Serialisieren nur auftauchen, wenn es gesetzt wurde - sonst
        // erzeugt jedes PATCH-DTO fuer jedes nicht angefasste Feld ein explizites `null`
        // und loest damit genau den Wipe aus, den Feld<T> verhindern soll.
        o.TypeInfoResolver = new DefaultJsonTypeInfoResolver().WithAddedModifier(ModifiziereFeldEigenschaften);
        return o;
    }

    private static void ModifiziereFeldEigenschaften(JsonTypeInfo typeInfo)
    {
        foreach (var eigenschaft in typeInfo.Properties)
            if (typeof(IFeldMarkierung).IsAssignableFrom(eigenschaft.PropertyType))
                eigenschaft.ShouldSerialize = (_, wert) => wert is not IFeldMarkierung f || f.Gesetzt;
    }
}
