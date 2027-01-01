using Microsoft.AspNetCore.Components;
using MudBlazor;
using Fortissimo.Web.Bausteine;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TerminartenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<TerminartDto> Arten { get; set; } = [];
        public List<InstrumententypDto> Typen { get; set; } = [];
        public List<StammdatenWertDto> Vortragsarten { get; set; } =
            [new(41, 9, "Marsch", 0, true), new(42, 9, "Konzert", 1, true)];

        /// Gesetzt heisst: die Stammdatenliste der Vortragsarten faellt aus.
        public bool VortragsartenFehlen { get; set; }

        public List<(HttpMethod Verfahren, string Adresse, string Rumpf)> Anfragen { get; } = [];

        /// Jeder Pfad UND jedes Verfahren einzeln; alles Uebrige wirft. Ein Sammelzweig
        /// ("alles, was kein GET ist") beantwortete die Vortragsarten-Abfrage mit der
        /// Terminartenliste - deren Felder passen zufaellig auf StammdatenWertDto, und jede
        /// Zusicherung ueber das Auswahlfeld waere damit wertlos gewesen (4c-Lehre 7).
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            var pfad = anfrage.RequestUri!.AbsolutePath;
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));

            if (anfrage.Method == HttpMethod.Get && pfad.EndsWith("/instrumententypen", StringComparison.Ordinal))
                return Json(Typen);
            if (anfrage.Method == HttpMethod.Get && pfad.EndsWith("/stammdaten/vortragsarten", StringComparison.Ordinal))
                return VortragsartenFehlen
                    ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    { Content = new StringContent("{\"message\":\"Stammdaten nicht erreichbar\"}", System.Text.Encoding.UTF8, "application/json") }
                    : Json(Vortragsarten);
            if (anfrage.Method == HttpMethod.Get && pfad.EndsWith("/terminarten", StringComparison.Ordinal))
                return Json(Arten);
            if (anfrage.Method == HttpMethod.Post && pfad.EndsWith("/terminarten", StringComparison.Ordinal))
                return new HttpResponseMessage(HttpStatusCode.Created)
                { Content = JsonContent.Create(Arten.FirstOrDefault() ?? Art(), options: JsonVertrag.Optionen) };
            if (anfrage.Method == HttpMethod.Patch && pfad.Contains("/terminarten/", StringComparison.Ordinal))
                return Json(Arten.FirstOrDefault() ?? Art());

            throw new InvalidOperationException($"unerwartete Anfrage: {anfrage.Method} {pfad}");
        }

        private static HttpResponseMessage Json<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    private static TerminartDto Art(int id = 1, string wert = "Umzug", int sortierung = 10, bool aktiv = true,
        int? preisCent = 25000, bool fuerStatistik = true, int? vortragsartId = 41,
        params (int Typ, int Stimme, int Anzahl)[] besetzung) =>
        new(id, wert, sortierung, aktiv, preisCent, fuerStatistik, vortragsartId,
            [.. besetzung.Select((b, i) => new MindestbesetzungZeileDto(100 + i, id, b.Typ, b.Stimme, b.Anzahl))]);

    private ApiHandler handler = null!;


    /// **Seit dem 2026-09-15 ist das Formular eine Seite, kein Dialog.** Die Tests rendern
    /// die Formularkomponente deshalb unmittelbar statt sie ueber die Liste zu oeffnen.
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Formular(TerminartDto? art)
    {
        return Render(b =>
        {
            b.OpenComponent<MudPopoverProvider>(0);
            b.CloseComponent();
            b.OpenComponent<MudDialogProvider>(1);
            b.CloseComponent();
            b.OpenComponent<TerminartFormular>(2);
            b.AddAttribute(3, "Art", art);
            b.AddAttribute(4, "Instrumententypen", (IReadOnlyList<InstrumententypDto>)handler.Typen);
            b.AddAttribute(5, "Vortragsarten", (IReadOnlyList<StammdatenWertDto>)handler.Vortragsarten);
            b.CloseComponent();
        });
    }

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler
        {
            Typen =
            [
                new(7, "Flöte", 10, true, []),
                new(8, "Trommel", 20, true, []),
            ],
        };
        Services.AddSingleton(ApiMit(handler));
    }

    [Test]
    public void Zeigt_den_Preisvorschlag_als_deutschen_Eurobetrag()
    {
        handler.Arten = [Art(preisCent: 25000)];

        var cut = MitDialogen<Terminarten>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("250,00 €"));
    }

    [Test]
    public void Ohne_Preisvorschlag_steht_ein_Strich()
    {
        handler.Arten = [Art(preisCent: null)];

        var cut = MitDialogen<Terminarten>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        // Spalte 2, nicht 1: Vor dem Preis steht seit der Vortragsart eine Spalte mehr.
        Assert.That(cut.FindAll("tbody tr td")[2].TextContent.Trim(), Is.EqualTo("–"));
    }

    [Test]
    public void Das_Formular_zeigt_die_Mindestbesetzung_mit_Instrumentennamen()
    {
        handler.Arten = [Art(besetzung: [(7, 1, 2)])];

        var cut = Formular(handler.Arten.First());
        Assert.That(cut.Find("form.fs-terminart").TextContent, Does.Contain("Flöte · 1. Stimme · mind. 2×"));
    }

    /// Die Mindestbesetzung kommt mit Id und TerminartId herein und darf so nicht wieder
    /// hinaus: MindestbesetzungSchreibDto kennt beide Felder nicht, forbidNonWhitelisted
    /// lehnte den PATCH mit 400 ab. Siehe Merker nested-response-roundtrip-validation-bug.
    [Test]
    public void Die_Mindestbesetzung_geht_ohne_Id_und_TerminartId_hinaus()
    {
        handler.Arten = [Art(besetzung: [(7, 1, 2)])];

        var cut = Formular(handler.Arten.First());

        // Eine Zeile entfernen aendert die Besetzung - nur dann geht sie ueberhaupt mit.
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Entfernen").Click();
        cut.Find("form.fs-terminart").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Patch), Is.True));
        var patch = handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Patch);
        Assert.That(patch.Rumpf, Does.Contain("\"mindestbesetzung\":[]"));
        Assert.That(patch.Rumpf, Does.Not.Contain("terminartId"));
        // Die Fixture setzt einen Preisvorschlag, der Dialog nicht - faellt preisEuro in
        // OnInitialized weg, ginge "preisvorschlagCent":null mit und loeschte ihn
        // unbemerkt (Abschlusspruefung 4b, WICHTIG 1).
        Assert.That(patch.Rumpf, Does.Not.Contain("preisvorschlagCent"), "Der unveraenderte Preisvorschlag darf nicht mitgehen.");
    }

    /// Abschlusspruefung 4b, KLEIN 6: Bei mehreren Zeilen hiessen alle Entfernen-Knoepfe
    /// gleich - ein Vorleseprogramm konnte sie nicht unterscheiden. Zwei Zeilen mit
    /// unterschiedlichem Instrument und unterschiedlicher Stimme beweisen, dass der
    /// aria-label je Zeile tatsaechlich mitgeht und sich unterscheidet.
    [Test]
    public void Jede_Entfernen_Zeile_traegt_einen_unterscheidbaren_aria_label()
    {
        handler.Arten = [Art(besetzung: [(7, 1, 2), (8, 2, 3)])];

        var cut = Formular(handler.Arten.First());

        var knoepfe = cut.FindAll("button").Where(b => b.TextContent.Trim() == "Entfernen").ToList();
        Assert.That(knoepfe, Has.Count.EqualTo(2));
        var labels = knoepfe.Select(b => b.GetAttribute("aria-label")).ToList();
        Assert.That(labels, Is.EquivalentTo(new[]
        {
            "Zeile Flöte, 1. Stimme entfernen",
            "Zeile Trommel, 2. Stimme entfernen",
        }));
    }

    /// Der Preis steht im Formular in Euro, im DTO in Cent - eine falsche Umrechnung faellt
    /// sonst erst auf, wenn jemand eine Rechnung mit dem hundertfachen Betrag schreibt.
    [Test]
    public void Der_eingegebene_Eurobetrag_geht_als_Cent_hinaus()
    {
        var cut = Formular(null);

        cut.Find("input[name=wert]").Change("Standkonzert");
        cut.Find("input[name=preis]").Change("12,50");
        cut.Find("form.fs-terminart").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Post), Is.True));
        var post = handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Post);
        Assert.That(post.Rumpf, Does.Contain("\"preisvorschlagCent\":1250"));
    }

    /// Der Klappweg ueber den MudPopoverProvider - tippen, warten, klicken. Ein direktes
    /// Setzen des Feldwerts umginge genau die Verdrahtung, die hier geprueft wird.
    ///
    /// Achtung: Die Mindestbesetzung rendert ebenfalls `div.mud-list-item`. Die Tests, die
    /// diesen Helfer benutzen, arbeiten deshalb mit einer Terminart OHNE Zeilen.
    private static void Waehle(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut, string feld, string text)
    {
        cut.Find($"input[name={feld}]").Input(text);
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);
        cut.FindAll("div.mud-list-item").First().Click();
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count == 0);
    }

    /// Die Liste loest die Id auf. Zwei Zeilen mit VERSCHIEDENEN Vortragsarten, damit ein
    /// Griff in die falsche Zeile auffaellt - und eine dritte ohne, die den Strich zeigt.
    [Test]
    public void Die_Liste_nennt_die_Vortragsart_im_Klartext()
    {
        handler.Arten =
        [
            Art(1, "Umzug", vortragsartId: 41),
            Art(2, "Standkonzert", vortragsartId: 42),
            Art(3, "Grillfest", vortragsartId: null),
        ];

        var cut = MitDialogen<Terminarten>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(3)));
        var spalte = cut.FindAll("tbody tr").Select(z => z.QuerySelectorAll("td")[1].TextContent.Trim()).ToList();
        Assert.That(spalte, Is.EqualTo(new[] { "Marsch", "Konzert", "–" }));
    }

    /// Faellt die Stammdatenliste aus, bleibt die Terminartenliste stehen - nur der Name der
    /// Vortragsart fehlt und wird als "#41" gezeigt. Eine Nebenliste darf die Hauptliste
    /// nicht umreissen (Ladehelfer.Notfalls).
    [Test]
    public void Ohne_Stammdaten_bleibt_die_Liste_stehen()
    {
        handler.VortragsartenFehlen = true;
        handler.Arten = [Art(1, "Umzug", vortragsartId: 41)];

        var cut = MitDialogen<Terminarten>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("tbody tr td")[0].TextContent.Trim(), Is.EqualTo("Umzug"));
            Assert.That(cut.FindAll("tbody tr td")[1].TextContent.Trim(), Is.EqualTo("#41"));
        });
    }

    /// Die gesetzte Vortragsart steht beim Oeffnen im Feld - sonst loeschte das erste
    /// Speichern sie stillschweigend.
    [Test]
    public void Das_Formular_belegt_die_Vortragsart_vor()
    {
        var art = Art(vortragsartId: 42);
        handler.Arten = [art];

        var cut = Formular(art);

        Assert.That(cut.Find("input[name=vortragsart]").GetAttribute("value"), Is.EqualTo("Konzert"));
    }

    [Test]
    public void Die_gewaehlte_Vortragsart_geht_beim_Anlegen_mit()
    {
        var cut = Formular(null);

        cut.Find("input[name=wert]").Change("Standkonzert");
        // "Konzert" ist der ZWEITE Eintrag - ein Griff auf den ersten faellt damit auf.
        Waehle(cut, "vortragsart", "Konzert");
        cut.Find("form.fs-terminart").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Post), Is.True));
        var post = handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Post);
        Assert.That(post.Rumpf, Does.Contain("\"vortragsartId\":42"));
    }

    /// Eine unveraenderte Vortragsart darf NICHT mitgehen - `Feld<int?>.Mit(null)` waere ein
    /// ausdrueckliches Loeschen, und genau das ist hier nicht gemeint.
    [Test]
    public void Eine_unveraenderte_Vortragsart_geht_beim_Speichern_nicht_mit()
    {
        var art = Art(vortragsartId: 42);
        handler.Arten = [art];

        var cut = Formular(art);
        cut.Find("input[name=wert]").Change("Umzug neu");
        cut.Find("form.fs-terminart").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Patch), Is.True));
        var patch = handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Patch);
        Assert.That(patch.Rumpf, Does.Not.Contain("vortragsartId"));
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = MitDialogen<Terminarten>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden.")));
    }

    /// Befund B2 der Nachpruefung von 4c, hier als Bestandsproblem seit 4b: Der Stern am
    /// Pflichtfeld versprach eine Pruefung, die es nicht gab. Jetzt sperrt das leere Feld
    /// den Knopf - die Regel selbst steht in `FormularDialog`/`Pflichtfeld`.
    [Test]
    public void Ohne_Namen_bleibt_das_Speichern_gesperrt()
    {
        var cut = Formular(null);

        Assert.That(cut.Find("form.fs-terminart button[type=submit]").HasAttribute("disabled"), Is.True,
            "Das leere Pflichtfeld sperrt das Speichern.");

        cut.Find("input[name=wert]").Change("Platzkonzert");

        cut.WaitForState(() => !cut.Find("form.fs-terminart button[type=submit]").HasAttribute("disabled"));
        Assert.Pass();
    }
}
