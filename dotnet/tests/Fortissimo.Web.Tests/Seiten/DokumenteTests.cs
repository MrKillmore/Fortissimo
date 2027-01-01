using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class DokumenteTests : SeitenTestBasis
{
    /// Der Handler wertet `nurFreie` AUS (Regel 7 der Testbasis, in 4c und 4d je einmal
    /// vergessen): Ohne das beantwortete er beide Formen gleich, und die Zusicherung
    /// "/dokumente fragt nur die freien Dateien" waere nirgends verriegelt.
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<string> Pfade { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            var pfad = a.RequestUri!.PathAndQuery;
            Pfade.Add(pfad);
            if (pfad.Contains("/stammdaten/"))
                return Task.FromResult(Antwort(new List<StammdatenWertDto>
                    { new(9, 4, "Noten", 10, true), new(12, 4, "Satzung", 20, true) }));
            var frei = pfad.Contains("nurFreie=true");
            return Task.FromResult(Antwort(frei
                ? new List<DateianhangDto> { Anhang(31, "Satzung 2026.pdf", entity: null) }
                : new List<DateianhangDto>
                {
                    Anhang(31, "Satzung 2026.pdf", entity: null),
                    Anhang(32, "Vertrag Ortsamt.pdf", entity: "Kunde"),
                }));
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    private static DateianhangDto Anhang(int id, string name, string? entity) =>
        new(id, name, "application/pdf", 3072, "key", 12, 5,
            new DateTime(2026, 1, 9, 7, 0, 0, DateTimeKind.Utc),
            entity is null ? [] : [new VerknuepfungZeileDto(600 + id, entity, 33)]);

    [Test]
    public void Die_Seite_fragt_nur_die_freien_Dateien()
    {
        var handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));

        var cut = MitDialogen<Dokumente>();
        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(handler.Pfade.Any(p => p == "/api/dateianhaenge?nurFreie=true"), Is.True);
            Assert.That(cut.Markup, Does.Not.Contain("Vertrag Ortsamt.pdf"));
            // "Dateien hochladen" seit v3.1.16: Die Seite steht nicht mehr in der
            // Seitenleiste - "Dateien" fuehrt seither in den Dateibrowser, und diese hier
            // haengt an dessen Hochladen-Knopf. Der blosse Name "Dateien" waere damit an
            // zwei Seiten vergeben, ohne zu sagen, was sie unterscheidet. Die Regel von
            // Befund B-13 (Ueberschrift = Punkt in der Seitenleiste) gilt unveraendert
            // weiter; sie greift jetzt am Dateibrowser, siehe DateibrowserTests.
            Assert.That(cut.Find("h1").TextContent, Is.EqualTo("Dateien hochladen"));
        });
    }

    /// Umgekehrt zur Fassung bis v3.1.16, die den Filter hier ausdruecklich VERLANGTE:
    /// Diese Seite ist das Hochladen, "der Hauptpunkt ist eigentlich der Datei-Upload"
    /// (Nutzer am 2026-09-16). Gesucht wird im Dateibrowser, der ueber alle Dateien des
    /// Vereins geht; hier liegen nur die freien, und die sind so wenige, dass ein Filter
    /// darueber nichts eingrenzt.
    [Test]
    public void Die_Seite_hat_keinen_Kategoriefilter_mehr()
    {
        Services.AddSingleton(ApiMit(new ApiHandler()));

        var cut = MitDialogen<Dokumente>();
        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 1);

        Assert.That(cut.FindAll("input[name='kategoriefilter']"), Is.Empty);
    }

    /// Das Hochladen selbst muss bleiben - es ist der ganze Zweck der Seite. Ohne diese
    /// Zusage koennte der Umbau von v3.1.16 die Seite still entkernen.
    [Test]
    public void Die_Seite_kann_weiterhin_hochladen()
    {
        Services.AddSingleton(ApiMit(new ApiHandler()));

        var cut = MitDialogen<Dokumente>();
        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 1);

        Assert.That(cut.FindAll("input[type='file']"), Has.Count.EqualTo(1));
    }
}
