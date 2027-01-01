using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;
using Fortissimo.Shared.Json;

namespace Fortissimo.Api.Tests.Shared;

public class FeldTests
{
    private sealed class Dto { public Feld<int?> MitgliedId { get; set; } public Feld<string> Email { get; set; } }
    private static readonly JsonSerializerOptions O = JsonEinstellungenFuerTests.Erzeuge();

    [Test]
    public void Fehlendes_Feld_ist_nicht_gesetzt()
    {
        var d = JsonSerializer.Deserialize<Dto>("{}", O)!;
        Assert.That(d.MitgliedId.Gesetzt, Is.False);
    }

    [Test]
    public void Null_ist_gesetzt_mit_Wert_null()
    {
        var d = JsonSerializer.Deserialize<Dto>("{\"mitgliedId\":null}", O)!;
        Assert.That(d.MitgliedId.Gesetzt, Is.True);
        Assert.That(d.MitgliedId.Wert, Is.Null);
    }

    [Test]
    public void Wert_ist_gesetzt()
    {
        var d = JsonSerializer.Deserialize<Dto>("{\"mitgliedId\":5,\"email\":\"a@b.de\"}", O)!;
        Assert.That(d.MitgliedId.Wert, Is.EqualTo(5));
        Assert.That(d.Email.Wert, Is.EqualTo("a@b.de"));
    }

    /// Regression: ein nicht gesetztes Feld darf beim Serialisieren gar nicht erst
    /// auftauchen - sonst wuerde ein Test, der einen PATCH-Rumpf aus einem DTO baut
    /// (Task 9: UpdateUserDto), fuer jedes nicht angefasste Feld ein explizites
    /// `null` erzeugen und damit genau den Wipe ausloesen, den Feld<T> verhindern soll.
    [Test]
    public void Nur_gesetzte_Felder_werden_serialisiert_und_der_Rest_bleibt_beim_Zurueck_lesen_ungesetzt()
    {
        var d = new Dto { MitgliedId = Feld<int?>.Mit(5), Email = Feld<string>.Leer };

        var json = JsonSerializer.Serialize(d, O);
        Assert.That(json, Is.EqualTo("{\"mitgliedId\":5}")); // "email" fehlt komplett - kein explizites null

        var zurueck = JsonSerializer.Deserialize<Dto>(json, O)!;
        Assert.That(zurueck.MitgliedId.Gesetzt, Is.True);
        Assert.That(zurueck.MitgliedId.Wert, Is.EqualTo(5));
        Assert.That(zurueck.Email.Gesetzt, Is.False);
    }

    [Test]
    public void Explizit_auf_null_gesetztes_Feld_wird_weiterhin_als_null_serialisiert()
    {
        var d = new Dto { MitgliedId = Feld<int?>.Mit(null), Email = Feld<string>.Leer };

        var json = JsonSerializer.Serialize(d, O);
        Assert.That(json, Is.EqualTo("{\"mitgliedId\":null}")); // Gesetzt=true, Wert=null - anders als "fehlt"
    }
}
