using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fortissimo.Shared.Json;

/// Nicht-generische Seite von `Feld&lt;T&gt;` - erlaubt `JsonEinstellungen`, jede
/// `Feld&lt;T&gt;`-Eigenschaft ueber `ShouldSerialize` zu erkennen, ohne den
/// konkreten T-Typ zur Laufzeit zu kennen (siehe `JsonEinstellungen.Anwenden`).
public interface IFeldMarkierung
{
    bool Gesetzt { get; }
}

/// Unterscheidet bei PATCH "Feld fehlt" (nichts aendern) von "Feld ist null"
/// (Wert loeschen).
public readonly record struct Feld<T>(bool Gesetzt, T? Wert) : IFeldMarkierung
{
    public static Feld<T> Mit(T? wert) => new(true, wert);
    public static readonly Feld<T> Leer = default;
}

public sealed class FeldKonverterFabrik : JsonConverterFactory
{
    public override bool CanConvert(Type t) => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Feld<>);
    public override JsonConverter CreateConverter(Type t, JsonSerializerOptions o) =>
        (JsonConverter)Activator.CreateInstance(typeof(FeldKonverter<>).MakeGenericType(t.GetGenericArguments()[0]))!;
}

public sealed class FeldKonverter<T> : JsonConverter<Feld<T>>
{
    public override bool HandleNull => true;
    public override Feld<T> Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) =>
        r.TokenType == JsonTokenType.Null ? new Feld<T>(true, default) : new Feld<T>(true, JsonSerializer.Deserialize<T>(ref r, o));
    public override void Write(Utf8JsonWriter w, Feld<T> v, JsonSerializerOptions o)
    {
        if (v.Wert is null) w.WriteNullValue(); else JsonSerializer.Serialize(w, v.Wert, o);
    }
}

// -- Validierungsattribute fuer Feld&lt;T&gt; -------------------------------------------
//
// DataAnnotations' eingebaute Attribute ([MinLength], [Range], [EmailAddress]) bekaemen auf
// einem `Feld&lt;T&gt;` die STRUKTUR zu sehen, nicht den Wert darin - deshalb je ein eigener
// Wrapper. Fuer alle gilt: Ein nicht gesetztes Feld ist immer gueltig, PATCH laesst es
// unangetastet. Ob ein gesetztes `null` erlaubt ist, entscheidet das jeweilige Attribut.

/// Mindestlaenge eines Pflichttextfelds. Ein gesetztes `null` ist ungueltig.
public sealed class FeldMindestlaengeAttribute(int minimum) : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        if (value is not Feld<string> feld || !feld.Gesetzt) return true;
        return feld.Wert is not null && feld.Wert.Length >= minimum;
    }
}

/// Hoechstlaenge eines Textfelds. **Ein gesetztes `null` ist gueltig** - das Gegenstueck
/// zu `FeldMindestlaenge`, wo es das nicht ist: Eine Obergrenze sagt nichts darueber, ob
/// das Feld ueberhaupt gefuellt sein muss. Wer beides braucht, setzt beide Attribute.
public sealed class FeldHoechstlaengeAttribute(int maximum) : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        if (value is not Feld<string> feld || !feld.Gesetzt || feld.Wert is null) return true;
        return feld.Wert.Length <= maximum;
    }
}

/// Ein gesetztes Feld darf nicht auf null geloescht werden, wo die Fachlogik das nicht
/// zulaesst - Listenfelder, eine Pflicht-Fremdschluessel-Id oder ein Status-Enum.
public sealed class FeldPflichtAttribute<T> : ValidationAttribute
{
    public override bool IsValid(object? value) => value is not Feld<T> feld || !feld.Gesetzt || feld.Wert is not null;
}

/// Wertebereich eines gesetzten `Feld&lt;int?&gt;`. Ein auf null geloeschtes Feld ist
/// gueltig - die Nullbarkeit regelt `FeldPflicht&lt;T&gt;`, hier geht es nur um die Grenzen
/// eines tatsaechlich angegebenen Werts.
public sealed class FeldBereichAttribute(int von, int bis = int.MaxValue) : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        if (value is not Feld<int?> feld || !feld.Gesetzt || feld.Wert is null) return true;
        return feld.Wert >= von && feld.Wert <= bis;
    }
}

/// Wie `FeldEmailAttribute`, aber fuer eine Spalte, die fachlich auf null gesetzt werden
/// darf - nur ein tatsaechlich angegebener Wert muss wie eine E-Mail-Adresse aussehen.
public sealed class FeldEmailOderNullAttribute : ValidationAttribute
{
    public FeldEmailOderNullAttribute() : base("E-Mail-Adresse ist ungültig") { }

    public override bool IsValid(object? value)
    {
        if (value is not Feld<string> feld || !feld.Gesetzt || feld.Wert is null) return true;
        return new EmailAddressAttribute().IsValid(feld.Wert);
    }
}

/// E-Mail-Adresse in einem Pflichtfeld: Ein gesetztes `null` ist ungueltig, die Adresse
/// laesst sich fachlich nicht loeschen.
public sealed class FeldEmailAttribute : ValidationAttribute
{
    public FeldEmailAttribute() : base("E-Mail-Adresse ist ungültig") { }

    public override bool IsValid(object? value)
    {
        if (value is not Feld<string> feld || !feld.Gesetzt) return true;
        return feld.Wert is not null && new EmailAddressAttribute().IsValid(feld.Wert);
    }
}
