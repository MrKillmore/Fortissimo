using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fortissimo.Api.Tests.Infrastruktur;

namespace Fortissimo.Api.Tests.Api;

public class HostTests
{
    private ApiFabrik fabrik = null!;
    private HttpClient client = null!;

    [OneTimeSetUp] public async Task Setup() { fabrik = await ApiFabrik.Neu("host"); client = fabrik.CreateClient(); }
    [OneTimeTearDown] public void Teardown() { client.Dispose(); fabrik.Dispose(); }

    [Test]
    public async Task Health_liefert_status_ok()
    {
        var r = await client.GetAsync("/health");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await r.Content.ReadAsStringAsync(), Is.EqualTo("{\"status\":\"ok\"}"));
    }

    /// Der Verlauf steckt seit dem 2026-09-18 nicht mehr hier drin, sondern hinter
    /// `/version/changelog` mit Anmeldung - siehe VersionEndpunktTests.
    [Test]
    public async Task Version_liefert_die_Nummer()
    {
        var json = await client.GetFromJsonAsync<JsonElement>("/version");
        Assert.That(json.GetProperty("version").GetString(), Does.Match(@"^\d+\.\d+\.\d+$"));
    }

    [Test]
    public async Task Unbekannte_Route_liefert_Nest_404()
    {
        var r = await client.GetAsync("/gibt-es-nicht");
        Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
