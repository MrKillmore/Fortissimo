using System.Text.Json;
using Fortissimo.Api.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;

namespace Fortissimo.Api.Tests.Common;

/// Direkte Tests auf `JsonEinstellungen.Validierungsantwort`, ohne Umweg ueber einen
/// echten Host: ein handgebautes `ActionContext`/`ModelState` reicht, um das
/// Nest-Validierungsformat zu pruefen (siehe auch `WireVertragTests` fuer denselben
/// Vertrag end-to-end ueber einen echten Controller).
public class ValidierungsantwortTests
{
    private static ActionContext Kontext() => new(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());

    private static string[] Meldungen(IActionResult ergebnis)
    {
        var result = (ObjectResult)ergebnis;
        Assert.That(result.StatusCode, Is.EqualTo(400));
        var json = JsonSerializer.Serialize(result.Value, JsonEinstellungen.Optionen);
        using var doc = JsonDocument.Parse(json);
        Assert.That(doc.RootElement.GetProperty("statusCode").GetInt32(), Is.EqualTo(400));
        Assert.That(doc.RootElement.GetProperty("error").GetString(), Is.EqualTo("Bad Request"));
        var message = doc.RootElement.GetProperty("message");
        Assert.That(message.ValueKind, Is.EqualTo(JsonValueKind.Array)); // message ist immer ein String-Array
        return message.EnumerateArray().Select(e => e.GetString()!).ToArray();
    }

    [Test]
    public void Mehrere_Fehler_werden_zu_einem_String_Array()
    {
        var ctx = Kontext();
        ctx.ModelState.AddModelError("Pflicht", "The Pflicht field is required.");
        ctx.ModelState.AddModelError("Email", "E-Mail ist ungültig.");

        var meldungen = Meldungen(JsonEinstellungen.Validierungsantwort(ctx));

        Assert.That(meldungen, Is.EquivalentTo(new[] { "The Pflicht field is required.", "E-Mail ist ungültig." }));
    }

    [Test]
    public void Leeres_ModelState_liefert_Standardmeldung()
    {
        var meldungen = Meldungen(JsonEinstellungen.Validierungsantwort(Kontext()));

        Assert.That(meldungen, Is.EqualTo(new[] { "Ungültige Anfrage" }));
    }

    [Test]
    public void Unbekanntes_JSON_Feld_wird_als_deutscher_Satz_ohne_Framework_Text_uebersetzt()
    {
        var ctx = Kontext();
        // So liefert ASP.NET diesen Fall tatsaechlich aus (empirisch mit einem echten
        // Controller geprueft, siehe task-5-report.md): Schluessel = "$.<feldname>"
        // (aus JsonException.Path), ErrorMessage = die rohe .NET-Ausnahmemeldung -
        // es gibt dabei KEIN Exception-Objekt in ModelError, nur den Text.
        ctx.ModelState.AddModelError("$.unbekannt",
            "The JSON property 'unbekannt' could not be mapped to any .NET member contained in type 'Fortissimo.Api.Tests.Infrastruktur.WireVertragController+Dto'.");

        var meldung = Meldungen(JsonEinstellungen.Validierungsantwort(ctx)).Single();

        Assert.That(meldung, Is.EqualTo("unbekannt darf nicht angegeben werden"));
        Assert.That(meldung, Does.Not.Contain(".NET"));
        Assert.That(meldung, Does.Not.Contain("Fortissimo.Api.Tests"));
    }

    [Test]
    public void Typfehler_wird_als_deutscher_Satz_ohne_Typnamen_uebersetzt()
    {
        var ctx = Kontext();
        ctx.ModelState.AddModelError("$.zahl",
            "The JSON value could not be converted to System.Int32. Path: $.zahl | LineNumber: 0 | BytePositionInLine: 34.");

        var meldung = Meldungen(JsonEinstellungen.Validierungsantwort(ctx)).Single();

        Assert.That(meldung, Is.EqualTo("zahl hat einen ungültigen Wert"));
        Assert.That(meldung, Does.Not.Contain("System.Int32"));
        Assert.That(meldung, Does.Not.Contain("BytePositionInLine"));
    }

    [Test]
    public void Ungueltiger_Aufzaehlungswert_aus_der_Querystring_wird_als_deutscher_Satz_uebersetzt()
    {
        var ctx = Kontext();
        // So liefert der Enum-Modelbinder bei [FromQuery] diesen Fall tatsaechlich aus
        // (empirisch geprueft, siehe ProtokollControllerTests/task-10-report.md): kein
        // JSON-Pfad, der Schluessel ist die rohe .NET-Eigenschaft in PascalCase.
        ctx.ModelState.AddModelError("Stufe", "The value 'EGAL' is not valid for Stufe.");

        var meldung = Meldungen(JsonEinstellungen.Validierungsantwort(ctx)).Single();

        Assert.That(meldung, Is.EqualTo("stufe hat einen ungültigen Wert"));
        Assert.That(meldung, Does.Not.Contain("is not valid"));
    }

    [Test]
    public void Echte_Validierungsmeldung_bleibt_unveraendert()
    {
        var ctx = Kontext();
        ctx.ModelState.AddModelError("Pflicht", "The Pflicht field is required.");

        var meldung = Meldungen(JsonEinstellungen.Validierungsantwort(ctx)).Single();

        Assert.That(meldung, Is.EqualTo("The Pflicht field is required."));
    }
}
