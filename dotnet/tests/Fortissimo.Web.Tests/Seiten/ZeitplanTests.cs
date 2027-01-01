using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Zeitplaene;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// <summary>
/// Prüft die Jobliste der Verwaltung: was sie zeigt und was ein Klick an den Server schickt.
/// </summary>
/// <remarks>
/// Geprüft werden Daten und Verhalten, keine Positionen im Dokument. Der Server wird durch einen
/// Handler ersetzt, die <c>Api</c>-Klasse bleibt echt, damit ein Roundtrip durch <c>JsonVertrag</c> mitgeprüft wird.
/// </remarks>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ZeitplanTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<ZeitplanAufgabeDto> Aufgaben { get; set; } = [];
        public List<(string Schluessel, UpdateZeitplanDto Dto)> Speicherungen { get; } = [];
        public List<string> Ausfuehrungen { get; } = [];
        public int LadeAufrufe { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (anfrage.Method == HttpMethod.Get && pfad.EndsWith("zeitplan"))
            {
                LadeAufrufe++;
                return Ok(Aufgaben);
            }

            if (anfrage.Method == HttpMethod.Put && pfad.Contains("zeitplan/"))
            {
                var schluessel = pfad[(pfad.LastIndexOf('/') + 1)..];
                var dto = (await anfrage.Content!.ReadFromJsonAsync<UpdateZeitplanDto>(JsonVertrag.Optionen, ct))!;
                Speicherungen.Add((schluessel, dto));
                return Ok(Aufgaben.Single(a => a.Schluessel == schluessel) with { Aktiv = dto.Aktiv, Takt = dto.Takt });
            }

            if (anfrage.Method == HttpMethod.Post && pfad.EndsWith("/ausfuehren"))
            {
                Ausfuehrungen.Add(pfad.Split('/')[^2]);
                return Ok(new LaufErgebnisDto(true, "3 Einträge entfernt"));
            }

            throw new InvalidOperationException($"Unerwartete Anfrage im Test: {anfrage.Method} {anfrage.RequestUri}");
        }

        private static HttpResponseMessage Ok<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    private ApiHandler handler = null!;

    private static ZeitplanAufgabeDto Aufgabe(string schluessel, string bezeichnung, bool aktiv = true, Takt? takt = null) =>
        new(schluessel, bezeichnung, $"Beschreibung von {bezeichnung}.", aktiv, takt ?? Takt.Taeglich(new TimeOnly(7, 0)),
            TaktText.Beschreibe(takt ?? Takt.Taeglich(new TimeOnly(7, 0))), true,
            aktiv ? new DateTime(2026, 11, 2, 6, 0, 0, DateTimeKind.Utc) : null, null, null, null, false, []);

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    /// <summary>Jeder Lauf erscheint mit Bezeichnung, Beschreibung und Zeitplan als Satz.</summary>
    [Test]
    public void Zeigt_jeden_Lauf_mit_Bezeichnung_Beschreibung_und_Satz()
    {
        handler.Aufgaben =
        [
            Aufgabe("a", "Erinnerungen"),
            Aufgabe("b", "Protokoll aufräumen", takt: Takt.AnWochentagen(Wochentage.SONNTAG, new TimeOnly(3, 40))),
        ];

        var cut = MitDialogen<Zeitplan>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Erinnerungen"));
            Assert.That(cut.Markup, Does.Contain("Beschreibung von Erinnerungen."));
            Assert.That(cut.Markup, Does.Contain("Jeden Tag um 7:00 Uhr"));
            Assert.That(cut.Markup, Does.Contain("Protokoll aufräumen"));
            Assert.That(cut.Markup, Does.Contain("Sonntags um 3:40 Uhr"));
        });
    }

    /// <summary>Ein Lauf ohne bisherigen Lauf sagt das, statt eine leere Zeile zu zeigen.</summary>
    [Test]
    public void Nennt_einen_noch_nie_gelaufenen_Lauf()
    {
        handler.Aufgaben = [Aufgabe("a", "Erinnerungen")];

        var cut = MitDialogen<Zeitplan>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Bisher noch nicht gelaufen.")));
    }

    /// <summary>Der Schalter schickt den Lauf mit geändertem Schalter und unverändertem Takt an den Server.</summary>
    [Test]
    public void Der_Schalter_speichert_aktiv_und_laesst_den_Takt_unveraendert()
    {
        handler.Aufgaben = [Aufgabe("erinnerungen", "Erinnerungen")];
        var cut = MitDialogen<Zeitplan>();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("input[type=checkbox]"), Is.Not.Empty));

        cut.Find("input[type=checkbox]").Change(false);

        cut.WaitForAssertion(() => Assert.That(handler.Speicherungen, Has.Count.EqualTo(1)));
        Assert.That(handler.Speicherungen[0].Schluessel, Is.EqualTo("erinnerungen"));
        Assert.That(handler.Speicherungen[0].Dto.Aktiv, Is.False);
        Assert.That(handler.Speicherungen[0].Dto.Takt, Is.EqualTo(Takt.Taeglich(new TimeOnly(7, 0))));
    }

    /// <summary>„Jetzt ausführen“ fragt erst zurück; ohne Bestätigung geht nichts an den Server.</summary>
    [Test]
    public void Jetzt_ausfuehren_fragt_erst_zurueck()
    {
        handler.Aufgaben = [Aufgabe("a", "Erinnerungen")];
        var cut = MitDialogen<Zeitplan>();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("button").Any(b => b.TextContent.Trim() == "Jetzt ausführen"), Is.True));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Jetzt ausführen").Click();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Was er tut, lässt sich nicht rückgängig machen.")));
        Assert.That(handler.Ausfuehrungen, Is.Empty);
    }

    /// <summary>Nach der Bestätigung läuft der Lauf, und die Liste wird neu geladen.</summary>
    [Test]
    public void Bestaetigen_fuehrt_aus_und_laedt_neu()
    {
        handler.Aufgaben = [Aufgabe("protokoll-bereinigung", "Protokoll aufräumen")];
        var cut = MitDialogen<Zeitplan>();
        cut.WaitForAssertion(() => Assert.That(handler.LadeAufrufe, Is.EqualTo(1)));
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Jetzt ausführen").Click();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("button").Any(b => b.TextContent.Trim() == "Ausführen"), Is.True));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Ausführen").Click();

        cut.WaitForAssertion(() => Assert.That(handler.Ausfuehrungen, Is.EqualTo(new[] { "protokoll-bereinigung" })));
        cut.WaitForAssertion(() => Assert.That(handler.LadeAufrufe, Is.EqualTo(2)));
    }

    /// <summary>Ein ausgeschalteter Lauf sagt, dass er nur auf Knopfdruck läuft, statt einen nächsten Termin zu nennen.</summary>
    [Test]
    public void Ein_ausgeschalteter_Lauf_nennt_keinen_naechsten_Termin()
    {
        handler.Aufgaben = [Aufgabe("a", "Erinnerungen", aktiv: false)];

        var cut = MitDialogen<Zeitplan>();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Deaktiviert"));
            Assert.That(cut.Markup, Does.Not.Contain("Nächster Lauf:"));
        });
    }
}
