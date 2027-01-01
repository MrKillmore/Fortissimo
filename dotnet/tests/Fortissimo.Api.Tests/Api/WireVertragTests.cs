using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;

namespace Fortissimo.Api.Tests.Api;

/// Prueft den Wire-Vertrag end-to-end ueber einen echten (test-only) Controller und
/// einen echten Host - nicht nur an Bauteilen wie `Validierungsantwort` isoliert.
/// `WireVertragController` lebt in `Infrastruktur/`, weil Fortissimo.Api in Task 5
/// bewusst keinen Endpunkt mit JSON-Rumpf hat (nur Health/Version).
public class WireVertragTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;

    [OneTimeSetUp] public async Task Setup() { fabrik = await ApiFabrik.Neu("wire"); client = fabrik.CreateClient(); }
    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    [Test]
    public async Task Unbekanntes_Feld_liefert_400_mit_deutscher_Meldung()
    {
        var r = await client.PostAsync("/test/wire-vertrag", JsonContent.Create(new { pflicht = "x", unbekannt = 1 }));

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var body = await r.Content.ReadAsStringAsync();
        Assert.That(body, Is.EqualTo("{\"statusCode\":400,\"message\":[\"unbekannt darf nicht angegeben werden\"],\"error\":\"Bad Request\"}"));
    }

    [Test]
    public async Task Typfehler_liefert_400_mit_deutscher_Meldung()
    {
        var r = await client.PostAsync("/test/wire-vertrag", JsonContent.Create(new { pflicht = "x", zahl = "keine-zahl" }));

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var body = await r.Content.ReadAsStringAsync();
        Assert.That(body, Is.EqualTo("{\"statusCode\":400,\"message\":[\"zahl hat einen ungültigen Wert\"],\"error\":\"Bad Request\"}"));
    }

    [Test]
    public async Task Fehlendes_Pflichtfeld_liefert_400_mit_String_Array()
    {
        var r = await client.PostAsync("/test/wire-vertrag", JsonContent.Create(new { bereich = "SYSTEM" }));

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var json = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(json.GetProperty("statusCode").GetInt32(), Is.EqualTo(400));
        Assert.That(json.GetProperty("message").ValueKind, Is.EqualTo(JsonValueKind.Array));
        Assert.That(json.GetProperty("error").GetString(), Is.EqualTo("Bad Request"));
    }

    [Test]
    public async Task Gueltige_Anfrage_liefert_Enum_als_Text_BigInt_als_Zeichenkette_und_null_Felder()
    {
        var r = await client.PostAsync("/test/wire-vertrag",
            JsonContent.Create(new { pflicht = "x", bereich = "SYSTEM", altId = (string?)null, zahl = 3 }));

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await r.Content.ReadAsStringAsync();
        Assert.That(body, Is.EqualTo("{\"pflicht\":\"x\",\"bereich\":\"SYSTEM\",\"altId\":null,\"zahl\":3}"));
    }

    [Test]
    public async Task Grosser_AltId_bleibt_verlustfrei_weil_er_als_Zeichenkette_geht()
    {
        var r = await client.PostAsync("/test/wire-vertrag",
            JsonContent.Create(new { pflicht = "x", bereich = "SYSTEM", altId = "9007199254740993" }));

        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var json = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.That(json.GetProperty("altId").ValueKind, Is.EqualTo(JsonValueKind.String));
        Assert.That(json.GetProperty("altId").GetString(), Is.EqualTo("9007199254740993"));
    }
}
