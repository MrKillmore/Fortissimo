using System.Text.Json;
using Fortissimo.Api.Common;

namespace Fortissimo.Api.Tests.Shared;

/// Nutzt bewusst `JsonEinstellungen.Optionen` (die Produktions-Optionen) statt
/// eigener `JsonSerializerOptions` und traegt KEIN `[JsonConverter(typeof(LongAlsZeichenkette))]`-
/// Attribut auf `AltId`: `LongAlsZeichenkette` ist global registriert (jedes `long?`
/// geht als Zeichenkette), und dieser Test soll durchfallen, sobald diese
/// Registrierung verschwindet - ein Attribut auf dem DTO wuerde das verdecken.
public class LongAlsZeichenketteTests
{
    private sealed class Dto { public int Id { get; set; } public long? AltId { get; set; } }

    [Test]
    public void Serialisiert_BigInt_als_Zeichenkette_verlustfrei()
    {
        var json = JsonSerializer.Serialize(new Dto { Id = 1, AltId = 9007199254740993 }, JsonEinstellungen.Optionen);
        Assert.That(json, Is.EqualTo("{\"id\":1,\"altId\":\"9007199254740993\"}"));
    }

    [Test]
    public void Null_bleibt_null()
    {
        var json = JsonSerializer.Serialize(new Dto { Id = 1, AltId = null }, JsonEinstellungen.Optionen);
        Assert.That(json, Is.EqualTo("{\"id\":1,\"altId\":null}"));
    }

    [Test]
    public void Liest_die_Zeichenkette_wieder_verlustfrei_als_long_ein()
    {
        var d = JsonSerializer.Deserialize<Dto>("{\"id\":1,\"altId\":\"9007199254740993\"}", JsonEinstellungen.Optionen)!;
        Assert.That(d.AltId, Is.EqualTo(9007199254740993L));
    }
}
