using System.Net;
using System.Text;
using Bunit;
using Fortissimo.Shared.Version;
using Fortissimo.Web.Bausteine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor.Services;

namespace Fortissimo.Web.Tests.Bausteine;

/// Der Fuss der Seitenleiste: Versionsnummer und Urheberrechtsvermerk.
///
/// Zwei Dinge sind hier zugesichert, und beide sind schon einmal verlorengegangen: dass
/// die Nummer VOM BACKEND kommt (nicht aus der Assembly der Oberflaeche - bei einem halben
/// Rollout stuenden dort zwei verschiedene Zahlen), und dass ein stummes oder kaputtes
/// Backend den Vermerk nicht mitreisst.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class SidebarfussTests : BunitContext
{
    /// Beantwortet `version` mit dem uebergebenen Zustand und zeichnet die Pfade auf.
    private sealed class VersionHandler(string? version = "2.0.0", HttpStatusCode code = HttpStatusCode.OK)
        : HttpMessageHandler
    {
        public List<string> Pfade { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            Pfade.Add(a.RequestUri!.AbsolutePath);
            if (version is null) return Task.FromResult(new HttpResponseMessage(code));

            var json = System.Text.Json.JsonSerializer.Serialize(
                new VersionsInfo(version, "Musterverein"), Fortissimo.Shared.Json.JsonVertrag.Optionen);
            return Task.FromResult(new HttpResponseMessage(code)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
        }
    }

    [SetUp]
    public void Setup()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<Sidebarfuss> Rendern(VersionHandler handler)
    {
        Services.AddSingleton(new Fortissimo.Web.Api.Api(
            new HttpClient(handler) { BaseAddress = new Uri("http://test.local/api/") }));

        // Seit v3.1.9 holt der Fuss die Versionsnummer ueber `Vereinsangaben` statt
        // unmittelbar ueber `Api` - dieselbe Antwort traegt den Vereinsnamen fuer die
        // Kopfleiste, und beide stehen nebeneinander auf jeder Verwaltungsseite.
        Services.AddScoped<Fortissimo.Web.Api.Vereinsangaben>();
        return Render<Sidebarfuss>();
    }

    [Test]
    public void Die_Versionsnummer_kommt_vom_Backend()
    {
        var handler = new VersionHandler("2.3.1");
        var cut = Rendern(handler);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Fortissimo 2.3.1"));
            // Der Beleg, dass die Zahl nicht eingebacken ist: Sie ist erfragt worden.
            Assert.That(handler.Pfade, Does.Contain("/api/version"));
        });
    }

    /// Der Urheberrechtsvermerk steht fest im Markup und haengt an keiner Antwort.
    [Test]
    public void Der_Urheberrechtsvermerk_nennt_den_Inhaber()
    {
        var cut = Rendern(new VersionHandler());

        Assert.That(cut.Markup, Does.Contain($"© {DateTime.Now.Year} Hans-Werner Schmidt"));
    }

    /// Antwortet das Backend nicht, faellt allein die Versionszeile weg - der Vermerk
    /// bleibt. Ein `Ladehelfer`, der die Ausnahme durchliesse, riesse hier die ganze
    /// Seitenleiste mit, und zwar auf JEDER Verwaltungsseite.
    [Test]
    public void Ohne_Antwort_bleibt_der_Vermerk_stehen()
    {
        var cut = Rendern(new VersionHandler(version: null, code: HttpStatusCode.InternalServerError));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Not.Contain("Fortissimo "));
            Assert.That(cut.Markup, Does.Contain("Hans-Werner Schmidt"));
        });
    }

    /// Kein Navigationspunkt: Ein Vorleseprogramm soll den Vermerk nicht als Eintrag der
    /// Hauptnavigation ansagen. Deshalb <footer role="contentinfo"> und kein MudNavLink.
    [Test]
    public void Der_Fuss_ist_kein_Navigationspunkt()
    {
        var cut = Rendern(new VersionHandler());

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("footer[role=contentinfo]"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("a"), Is.Empty);
        });
    }
}
