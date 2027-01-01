using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mein;
using Fortissimo.Web.Seiten.Mein;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Gegen einen Fake-Api (echte `Api`-Klasse, gefaketer HttpMessageHandler) statt gegen
/// eine Attrappe der Klasse selbst - siehe Begruendung in TermineTests.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ProbenTests : SeitenTestBasis
{
    /// Beantwortet `GET mein/proben` mit dem hinterlegten Stand. Seit dem 2026-09-15 ist das
    /// eine LISTE von Reihen: Wer keiner zugeordnet ist, bekommt `[]` und eine 200 - die
    /// fruehere 204 mit leerem Rumpf gibt es nicht mehr (MeinController.GetProben).
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<MeineProbenDto> Proben { get; set; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            if (anfrage.Method == HttpMethod.Get && anfrage.RequestUri!.AbsolutePath.EndsWith("mein/proben"))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(Proben, options: JsonVertrag.Optionen),
                });
            }

            throw new InvalidOperationException($"Unerwartete Anfrage im Test: {anfrage.Method} {anfrage.RequestUri}");
        }
    }

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<Proben> Gerendert() => Render<Proben>();

    private static MeineProbenDto Reihe(
        int? wochentag = null, string? startzeit = null, string? endzeit = null, string? probenort = null,
        List<MeineEinzelprobeDto>? einzelproben = null, int id = 1, string name = "Hauptprobe") =>
        new(id, name, wochentag, startzeit, endzeit, probenort, einzelproben ?? []);

    /// Ohne Probenreihe (leere Liste) steht dort ein Satz, keine leere Flaeche und kein Fehler.
    [Test]
    public void Ohne_Probenreihe_erscheint_ein_Hinweis()
    {
        handler.Proben = [];

        var cut = Gerendert();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Du bist aktuell keiner Probenreihe zugeordnet.")));
    }

    /// Kopfzeile der Reihe: Wochentag, Zeitspanne und Probenort, mit " · " getrennt und
    /// ohne haengende Trenner, wenn ein Teil fehlt.
    [TestCase(1, "18:00", "20:00", "Vereinsheim", "Montag · 18:00–20:00 · Vereinsheim")]
    [TestCase(null, "18:00", "20:00", null, "18:00–20:00")]
    [TestCase(3, null, null, null, "Mittwoch")]
    public void Setzt_die_Kopfzeile_der_Probenreihe_zusammen(int? wochentag, string? von, string? bis, string? ort, string erwartet)
    {
        handler.Proben = [Reihe(wochentag, von, bis, ort)];

        var cut = Gerendert();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain(erwartet)));
    }

    /// Eine ausgefallene Probe ist als solche gekennzeichnet - im Text, nicht nur in
    /// blasserer Schrift.
    [Test]
    public void Kennzeichnet_ausgefallene_Proben()
    {
        handler.Proben = [Reihe(einzelproben:
        [
            new MeineEinzelprobeDto(1, new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc), EinzelprobeStatus.AUSGEFALLEN, null, null, null),
            new MeineEinzelprobeDto(2, new DateTime(2026, 6, 8, 0, 0, 0, DateTimeKind.Utc), EinzelprobeStatus.STATTFINDEND, null, null, null),
        ])];

        var cut = Gerendert();

        cut.WaitForAssertion(() =>
        {
            // Genau eine der beiden Proben ist markiert - die andere findet ganz normal statt.
            var treffer = System.Text.RegularExpressions.Regex.Matches(cut.Markup, "Fällt aus").Count;
            Assert.That(treffer, Is.EqualTo(1));
        });
    }

    /// Kleinigkeit der Abschlusspruefung: `Wochentage[wochentag]` warf bislang blind zu -
    /// ein unerwarteter Serverwert (ausserhalb 0..6) durfte das Rendern nicht mit
    /// `IndexOutOfRangeException` umreissen.
    [Test]
    public void Uebersteht_einen_Wochentag_ausserhalb_des_gueltigen_Bereichs()
    {
        handler.Proben = [Reihe(wochentag: 99, startzeit: "18:00", endzeit: "20:00")];

        var cut = Gerendert();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("18:00–20:00")));
    }

    /// Ein Netzwerkfehler (keine abgeschlossene Antwort, also kein `ApiFehler`) darf die
    /// Seite nicht umreissen - Korrekturrunde 1: `Laden()` fing bislang nur `ApiFehler`,
    /// siehe `MitgliedLayoutTests` fuer denselben Fall in Aufgabe 4.
    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        // Ueberschreibt die Setup-Registrierung - die letzte Registrierung gewinnt.
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = Gerendert();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden.")));
    }

    /// Der eigentliche Grund der Umstellung: Ein Ausbilder probt in zwei Reihen und muss
    /// beide Terminlisten sehen - vorher zeigte die Seite genau eine.
    [Test]
    public void Zeigt_mehrere_Probenreihen_untereinander()
    {
        handler.Proben =
        [
            Reihe(id: 1, name: "Hauptprobe", wochentag: 1, einzelproben:
                [new MeineEinzelprobeDto(1, new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc), EinzelprobeStatus.STATTFINDEND, null, null, null)]),
            Reihe(id: 2, name: "Anfängerprobe", wochentag: 3),
        ];

        var cut = Gerendert();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Hauptprobe"));
            Assert.That(cut.Markup, Does.Contain("Anfängerprobe"));
            // Die zweite Reihe hat keine Termine - das sagt die Seite, statt sie stumm
            // wegzulassen und damit wie eine fehlende Reihe aussehen zu lassen.
            Assert.That(cut.Markup, Does.Contain("Keine anstehenden Termine."));
        });
    }
}
