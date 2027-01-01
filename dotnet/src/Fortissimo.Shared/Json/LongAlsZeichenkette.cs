using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fortissimo.Shared.Json;

/// Prisma-BigInt (altId) geht als Zeichenkette ueber die API - eine JavaScript-Zahl
/// traegt grosse Ganzzahlen nicht verlustfrei.
public sealed class LongAlsZeichenkette : JsonConverter<long?>
{
    public override bool HandleNull => true;
    public override long? Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) =>
        r.TokenType switch { JsonTokenType.Null => null, JsonTokenType.String => long.Parse(r.GetString()!), _ => r.GetInt64() };
    public override void Write(Utf8JsonWriter w, long? v, JsonSerializerOptions o)
    {
        if (v is null) w.WriteNullValue(); else w.WriteStringValue(v.Value.ToString());
    }
}
