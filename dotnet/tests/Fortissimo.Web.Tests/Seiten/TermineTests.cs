using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mein;
using Fortissimo.Web.Seiten.Mein;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Gegen einen Fake-Api (echte `Api`-Klasse, gefaketer HttpMessageHandler) statt gegen
/// eine Attrappe der Klasse selbst - `Api` ist sealed, und ein echter Roundtrip durch
/// `JsonVertrag` deckt eine falsche Feldzuordnung eher auf als ein reines Mock.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TermineTests : SeitenTestBasis
{
    /// Beantwortet `GET mein/termine` mit dem hinterlegten Stand und `PATCH
    /// mein/zusagen/{id}` mit 204 - mehr braucht keiner der vier Faelle dieser Seite.
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<MeinTerminDto> Termine { get; set; } = [];
        public int LadeAufrufe { get; private set; }
        public List<(int ZusageId, ZusageStatus Status)> Antworten { get; } = [];
        public List<int> KalenderAufrufe { get; } = [];
        public int ListeAufrufe { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;

            if (anfrage.Method == HttpMethod.Get && pfad.EndsWith("mein/termine"))
            {
                LadeAufrufe++;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(Termine, options: JsonVertrag.Optionen),
                };
            }

            if (anfrage.Method == HttpMethod.Get && pfad.EndsWith("mein/termine/liste"))
            {
                ListeAufrufe++;
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent("%PDF-1.4"u8.ToArray()) };
            }

            if (anfrage.Method == HttpMethod.Get && pfad.Contains("mein/termine/") && pfad.EndsWith("/kalender"))
            {
                KalenderAufrufe.Add(int.Parse(anfrage.RequestUri!.Segments[^2].TrimEnd('/')));
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("BEGIN:VCALENDAR\nEND:VCALENDAR"),
                };
            }

            if (anfrage.Method == HttpMethod.Patch && pfad.Contains("mein/zusagen/"))
            {
                var dto = await anfrage.Content!.ReadFromJsonAsync<UpdateMeineZusageDto>(JsonVertrag.Optionen, ct);
                var zusageId = int.Parse(anfrage.RequestUri!.Segments[^1]);
                Antworten.Add((zusageId, dto!.Status!.Value));
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            throw new InvalidOperationException($"Unerwartete Anfrage im Test: {anfrage.Method} {anfrage.RequestUri}");
        }
    }

    private ApiHandler handler = null!;

    private static MeinTerminInfoDto Info() => new(
        1, "Sommerfest", new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc), "Umzug",
        null, null, null, null, null, null, null);

    private static MeinTerminDto Termin(
        int zusageId = 1, ZusageStatus status = ZusageStatus.OFFEN, bool antwortMoeglich = true, string? fuerName = null) =>
        new(zusageId, status, 1, fuerName, new DateTime(2026, 6, 10, 0, 0, 0, DateTimeKind.Utc), antwortMoeglich, Info());

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    /// `AbzeichenNeu` kommt in der echten Oberflaeche aus `MitgliedLayout` als
    /// `CascadingValue` - hier reicht ein eigener, direkt um `Termine` gelegter.
    private IRenderedComponent<Termine> Gerendert(Func<Task>? abzeichenNeu = null) =>
        Render<CascadingValue<Func<Task>?>>(p => p
                .Add(c => c.Value, abzeichenNeu)
                .Add(c => c.IsFixed, true)
                .AddChildContent<Termine>())
            .FindComponent<Termine>();

    private static string? Beschriftung(IRenderedComponent<Termine> cut, string text) =>
        cut.FindAll("button").Select(b => b.TextContent.Trim()).FirstOrDefault(t => t == text);

    /// Mit Terminen gibt es den Druckknopf, und ein Klick holt die Terminliste vom Server.
    [Test]
    public void Druckknopf_holt_die_Terminliste()
    {
        handler.Termine = [Termin()];

        var cut = Gerendert();
        cut.WaitForAssertion(() => Assert.That(Beschriftung(cut, "Drucken"), Is.EqualTo("Drucken")));
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Drucken").Click();

        cut.WaitForAssertion(() => Assert.That(handler.ListeAufrufe, Is.EqualTo(1)));
    }

    /// Ohne Termine gibt es nichts zu drucken, also auch keinen Knopf.
    [Test]
    public void Ohne_Termine_gibt_es_keinen_Druckknopf()
    {
        handler.Termine = [];

        var cut = Gerendert();

        cut.WaitForAssertion(() => Assert.That(handler.LadeAufrufe, Is.EqualTo(1)));
        Assert.That(Beschriftung(cut, "Drucken"), Is.Null);
    }

    /// Eine offene, noch beantwortbare Zusage zeigt beide Knoepfe.
    [Test]
    public void Zeigt_Zusagen_und_Absagen_solange_die_Frist_laeuft()
    {
        handler.Termine = [Termin(antwortMoeglich: true)];

        var cut = Gerendert();

        cut.WaitForAssertion(() =>
        {
            Assert.That(Beschriftung(cut, "Zusagen"), Is.EqualTo("Zusagen"));
            Assert.That(Beschriftung(cut, "Absagen"), Is.EqualTo("Absagen"));
        });
    }

    /// Nach Fristablauf steht dort ein Satz statt eines Knopfes - ein Knopf, der 400
    /// zurueckbringt, ist schlechter als keiner.
    [Test]
    public void Zeigt_nach_Fristablauf_keine_Knoepfe()
    {
        handler.Termine = [Termin(antwortMoeglich: false)];

        var cut = Gerendert();

        cut.WaitForAssertion(() =>
        {
            Assert.That(Beschriftung(cut, "Zusagen"), Is.Null);
            Assert.That(Beschriftung(cut, "Absagen"), Is.Null);
            Assert.That(cut.Markup, Does.Contain("Die Antwortfrist ist abgelaufen."));
        });
    }

    /// Nach einer Antwort wird die Liste neu geladen **und** das Abzeichen nachgezogen.
    /// Ohne das zweite blieb in der bestehenden Oberflaeche das Abzeichen stehen, waehrend
    /// die Karte daneben schon aktuell war.
    [Test]
    public async Task Laedt_nach_einer_Antwort_Liste_und_Abzeichen_neu()
    {
        handler.Termine = [Termin(zusageId: 7, antwortMoeglich: true)];
        var abzeichenAufrufe = 0;

        var cut = Gerendert(() =>
        {
            abzeichenAufrufe++;
            return Task.CompletedTask;
        });

        cut.WaitForAssertion(() => Assert.That(handler.LadeAufrufe, Is.EqualTo(1)));

        cut.WaitForElement("button");
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Zusagen").Click();

        await cut.WaitForAssertionAsync(() =>
        {
            Assert.That(handler.Antworten, Is.EqualTo(new[] { (7, ZusageStatus.ZUGESAGT) }));
            Assert.That(handler.LadeAufrufe, Is.EqualTo(2));
            Assert.That(abzeichenAufrufe, Is.EqualTo(1));
        });
    }

    /// Eine Zusage fuer ein Kind traegt dessen Namen - sonst weiss niemand, fuer wen er
    /// gerade zusagt.
    [Test]
    public void Nennt_den_Namen_wenn_die_Zusage_fuer_ein_Kind_gilt()
    {
        handler.Termine = [Termin(fuerName: "Lena")];

        var cut = Gerendert();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Lena")));
    }

    /// **Befund B10 der Modulpruefung der Terminliste.** Die beiden Kartenknoepfe der
    /// Terminkarte standen seit Plan 3 ungeprueft da: Entfernte man beide `Kartenlinks` aus
    /// `Bausteine/TerminKarte.razor`, blieben alle 490 Tests gruen. Geprueft wird die
    /// EXISTENZ je Ort und die Unterscheidbarkeit fuer ein Vorleseprogramm - nicht die
    /// Groessenstufe, die 4d nebenbei geaendert hat.
    [Test]
    public void Treffpunkt_und_Auftrittsort_tragen_je_zwei_Kartenknoepfe()
    {
        handler.Termine =
        [
            Termin() with { Termin = Info() with { Auftrittsort = "Marktplatz", Treffpunkt = "Halle" } },
        ];

        var cut = Gerendert();

        cut.WaitForAssertion(() =>
            Assert.That(cut.FindAll("a[aria-label]").Select(a => a.GetAttribute("aria-label")), Is.EqualTo(new[]
            {
                "Treffpunkt bei Google Maps öffnen",
                "Treffpunkt bei Apple Maps öffnen",
                "Auftrittsort bei Google Maps öffnen",
                "Auftrittsort bei Apple Maps öffnen",
            })));
    }

    /// Ein Netzwerkfehler (keine abgeschlossene Antwort, also kein `ApiFehler`) darf die
    /// Seite nicht umreissen - Korrekturrunde 2 zu Aufgabe 6: `Laden()` fing bislang nur
    /// `ApiFehler`, siehe `MitgliedLayoutTests` fuer denselben Fall in Aufgabe 4.
    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        // Ueberschreibt die Setup-Registrierung - die letzte Registrierung gewinnt.
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = Gerendert();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden.")));
    }

    /// Die Kalenderuebernahme sitzt seit dem 2026-09-15 als Symbol im Kopf der Karte
    /// statt als Textzeile darunter (Wunsch des Nutzers). Ein Symbol ohne Aufschrift ist
    /// fuer ein Vorleseprogramm nur so gut wie sein Name - deshalb wird hier ueber das
    /// aria-label gesucht und nicht ueber eine Position im Markup.
    ///
    /// Zugleich der Beleg, dass der Wechsel von `MudLink` auf `MudIconButton` die
    /// Tastaturbedienung nicht verschlechtert hat: Ein echtes <button> ist von sich aus in
    /// der Tab-Reihenfolge - der frühere Link ohne Href war es nicht und brauchte dafuer
    /// ein eigenes tabindex plus einen Enter-Behandler.
    [Test]
    public void Das_Kalendersymbol_laedt_den_Termin_und_ist_benannt()
    {
        handler.Termine = [Termin(zusageId: 42)];

        var cut = Gerendert();

        cut.WaitForAssertion(() =>
            Assert.That(cut.FindAll("[aria-label='In meinen Kalender übernehmen']"), Has.Count.EqualTo(1)));

        var knopf = cut.Find("[aria-label='In meinen Kalender übernehmen']");
        Assert.That(knopf.TagName, Is.EqualTo("BUTTON"), "Ein echtes <button>, damit es ohne Nachhilfe in der Tab-Reihenfolge steht.");

        knopf.Click();

        cut.WaitForAssertion(() => Assert.That(handler.KalenderAufrufe, Is.EqualTo(new[] { 42 })));
    }
}
