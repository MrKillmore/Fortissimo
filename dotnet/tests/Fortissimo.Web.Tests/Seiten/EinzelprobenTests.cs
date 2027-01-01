using Microsoft.AspNetCore.Components;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Einzelproben;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Probenreihen;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

/// Heisst NICHT `ProbenTests` - der Name gehoert seit Plan 3 zu Seiten/Mein/Proben.razor.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class EinzelprobenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];
        public List<ProbenreiheDto> Reihen { get; set; } = [Reihe()];
        public List<EinzelprobeDto> Proben { get; set; } = [];
        public (HttpStatusCode Stand, string Meldung)? Fehler { get; set; }

        /// Ab dem Setzen scheitert jedes LADEN mit einem Verbindungsabbruch - fuer den
        /// Nachladefall, in dem schon etwas auf dem Schirm steht.
        public bool LadenFaellt { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            var pfad = a.RequestUri!.PathAndQuery;
            var rumpf = a.Content is null ? "" : await a.Content.ReadAsStringAsync(ct);
            Anfragen.Add((a.Method, pfad, rumpf));
            if (LadenFaellt && a.Method == HttpMethod.Get)
                throw new HttpRequestException("Verbindung fehlgeschlagen");
            if (Fehler is { } f && a.Method != HttpMethod.Get)
                return new HttpResponseMessage(f.Stand)
                {
                    Content = JsonContent.Create(
                        new { statusCode = (int)f.Stand, message = f.Meldung, error = "Bad Request" },
                        options: JsonVertrag.Optionen),
                };
            if (a.Method == HttpMethod.Delete) return Antwort(new { success = true });
            if (a.Method == HttpMethod.Post || a.Method == HttpMethod.Patch) return Antwort(Probe());
            if (pfad.EndsWith("/einzelproben")) return Antwort(Proben);
            // EINE Probe (`GET einzelproben/{id}`) - die Formularseite holt sie so. Der
            // Zweig steht VOR dem Sammelzweig darunter, sonst bekaeme sie die
            // Probenreihenliste gereicht und stuende leer da.
            if (pfad.Contains("/einzelproben/")) return Antwort(Probe());
            return Antwort(Reihen);
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    /// Fixture-Regel: Id 71 (nicht 1), Wochentag 4 (nicht 1), Sortierung 20 (nicht 0),
    /// alle Textfelder gesetzt.
    private static ProbenreiheDto Reihe(int id = 71, string wert = "Anfänger") =>
        new(id, wert, 4, "18:00", "19:30", "Gemeindesaal", 20, true);

    /// Fixture-Regel: Id 55, AUSGEFALLEN (nicht der erste Enum-Wert und nicht der
    /// Standardfall), alle drei Textfelder gesetzt, Datum mit UTC-Mitternacht.
    private static EinzelprobeDto Probe(int id = 55, int reiheId = 71,
        EinzelprobeStatus status = EinzelprobeStatus.AUSGEFALLEN) => new(
        id, reiheId, new DateTime(2026, 3, 12, 0, 0, 0, DateTimeKind.Utc), status,
        "Turnhalle", "Uniform mitbringen", "Marsch, dann Choral",
        new DateTime(2026, 1, 5, 8, 0, 0, DateTimeKind.Utc));

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(ApiHandler handler, int id = 71)
    {
        Services.AddSingleton(ApiMit(handler));
        return Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudDialogProvider>(1);
            builder.CloseComponent();
            builder.OpenComponent<Fortissimo.Web.Seiten.Verwaltung.Einzelproben>(2);
            builder.AddAttribute(3, "Id", id);
            builder.CloseComponent();
        });
    }

    [Test]
    public void Der_Titel_nennt_die_Probenreihe()
    {
        var handler = new ApiHandler { Proben = [Probe()] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        // Die Vorlage zeigt hier buchstaeblich "Einzelproben{probenreihe ? ...}" - ein
        // JSX-Literal statt einer Interpolation (gemeldeter Vorlagenfehler).
        Assert.That(cut.Find("h1").TextContent, Is.EqualTo("Einzelproben – Anfänger"));
    }

    [Test]
    public void Eine_unbekannte_Probenreihe_sagt_es()
    {
        var handler = new ApiHandler { Reihen = [Reihe(72, "Andere")] };

        var cut = Seite(handler, id: 71);
        cut.WaitForState(() => cut.FindAll("div[role='alert']").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("div[role='alert']").TextContent, Does.Contain("Diese Probenreihe gibt es nicht."));
            // Und die Einzelproben werden gar nicht erst gefragt.
            Assert.That(handler.Anfragen.Any(x => x.A.EndsWith("/einzelproben")), Is.False);
        });
    }

    [Test]
    public void Die_drei_sichtbaren_Spalten_zeigen_Datum_Status_und_Ort()
    {
        var handler = new ApiHandler { Proben = [Probe()] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        var zellen = cut.FindAll("tbody tr td").Select(z => z.TextContent.Trim()).ToList();
        Assert.Multiple(() =>
        {
            // Ein KALENDERTAG: UTC-Mitternacht, unverschoben. Unter New York staende hier
            // sonst der 11.03.
            Assert.That(zellen[0], Is.EqualTo("12.03.2026"));
            Assert.That(zellen[1], Is.EqualTo("Fällt aus"));
            Assert.That(zellen[2], Is.EqualTo("Turnhalle"));
        });
    }

    [Test]
    public void Anlegen_schickt_das_Datum_als_UTC_Mitternacht()
    {
        var handler = new ApiHandler();

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='neues-datum']").Count == 1);

        // `.Change(…)` am MudDatePicker - dort gibt es onchange, aber kein oninput
        // (in 4d gemessen, genau umgekehrt zum Auswahlfeld).
        cut.Find("input[name='neues-datum']").Change("12.03.2026");
        cut.WaitForState(() => !cut.Find("button.fs-anlegen").HasAttribute("disabled"));
        cut.Find("button.fs-anlegen").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Post));
        var post = handler.Anfragen.Single(x => x.V == HttpMethod.Post);
        Assert.Multiple(() =>
        {
            // Pfadzusicherung (Regel 9): 71, nicht 1.
            Assert.That(post.A, Is.EqualTo("/api/probenreihen/71/einzelproben"));
            // `Is.EqualTo` auf den GANZEN Rumpf: zugleich Anwesenheits- und
            // Abwesenheitszusicherung. `JsonVertrag` setzt DefaultIgnoreCondition = Never,
            // die vier ungesetzten Felder stehen also als null drin - die 4d-Falle S1-1.
            Assert.That(post.R, Is.EqualTo(
                "{\"datum\":\"2026-03-12T00:00:00Z\",\"status\":null,\"abweichenderProbenort\":null,"
                + "\"sonderausruestungsHinweis\":null,\"probenplan\":null}"));
        });
    }

    [Test]
    public void Ohne_Datum_ist_der_Anlegen_Knopf_gesperrt()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("button.fs-anlegen").Count == 1);

        Assert.That(cut.Find("button.fs-anlegen").HasAttribute("disabled"), Is.True);
    }

    [Test]
    public void Nach_dem_Anlegen_wird_die_Liste_neu_geholt_und_das_Feld_geleert()
    {
        var handler = new ApiHandler();

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='neues-datum']").Count == 1);
        cut.Find("input[name='neues-datum']").Change("12.03.2026");
        cut.Find("button.fs-anlegen").Click();

        cut.WaitForState(() => handler.Anfragen.Count(x => x.A == "/api/probenreihen/71/einzelproben"
            && x.V == HttpMethod.Get) == 2);
        cut.WaitForState(() => cut.Find("button.fs-anlegen").HasAttribute("disabled"));
        Assert.Pass();
    }

    /// **Die Zeile fuehrt jetzt auf die Formularseite**, statt einen Dialog zu oeffnen
    /// (Vorgabe vom 2026-09-15: alle Formulare sind Einzelseiten). Der frueher hier
    /// gepruefte Fall - eine erneute Parameterzuweisung darf die Eingabe nicht
    /// ueberschreiben - liegt seither im Formular selbst und braucht keinen Dialog mehr.
    [Test]
    public void Die_Zeile_fuehrt_auf_die_Formularseite()
    {
        var handler = new ApiHandler { Proben = [Probe()] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        cut.Find("tbody tr").Click();

        var navigation = (Bunit.TestDoubles.BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.EndWith("/einzelproben/55/bearbeiten"));
    }

    /// Befund B-5 der Modulpruefung: `Href="/nirgendwo"` blieb gruen. Die beiden anderen Wege
    /// der Modulgruppe waren zugesichert, dieser dritte nicht.
    [Test]
    public void Der_Weg_zur_Uebersicht_fuehrt_auf_die_Probenreihenliste()
    {
        var handler = new ApiHandler { Proben = [Probe()] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        var uebersicht = cut.FindAll("a").First(a => a.TextContent.Contains("Zur Übersicht"));
        Assert.That(uebersicht.GetAttribute("href"), Is.EqualTo("/probenreihen"));
    }
    // -- Das Formular selbst (Nutzerbefund vom 2026-09-20) ---------------------------
    //
    // "Wenn man ... in den Einzelproben ist und man dort etwas aendert und speichert,
    // landet man in Mein Bereich - und nicht wieder in den Einzelproben."
    //
    // Ursache war ein uebriggebliebenes `Navigation.NavigateTo("")` im Formular: Ein
    // leeres Ziel ist die WURZEL, und die leitet auf /mein/termine um (`Seiten/Start.razor`).
    // Entstanden am 2026-09-15, als das Formular eine eigene Seite wurde und dabei ZWEI
    // Navigationsaufrufe bekam; am 2026-09-19 wurde beim Umbau "Speichern bleibt stehen"
    // der richtige entfernt und der leere blieb liegen.
    //
    // Die Zusicherung haengt deshalb an der Regel, die seit v3.1.55 fuer ALLE Formulare
    // gilt: **Ein Aenderungs-Speichern navigiert ueberhaupt nicht.** Man bleibt stehen und
    // kann weiterarbeiten; der Weg zurueck steht als eigener Knopf da.

    /// Baut die Formularseite auf - und stellt den NavigationManager dabei auf ihre ECHTE
    /// Adresse. Ohne das steht er von Haus aus auf `http://localhost/`, also genau dort,
    /// wohin der Fehler sprang; "geblieben" und "auf die Wurzel gesprungen" waeren dann
    /// nicht zu unterscheiden. Genau in dieser Falle steckte die erste Fassung des Tests
    /// darunter: Sie war gruen, obwohl der Fehler noch drin war.
    ///
    /// Die Reihenfolge ist Pflicht: **erst registrieren, dann einen Dienst holen.** bUnit
    /// sperrt den Dienstbehaelter, sobald das erste Mal etwas daraus gelesen wurde.
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Formular(ApiHandler handler)
    {
        Services.AddSingleton(ApiMit(handler));
        Navigation().NavigateTo("/einzelproben/55/bearbeiten");
        // Von Hand statt ueber `MitDialogen`: Die Seite braucht ihren Routenparameter, und
        // die Abkuerzung nimmt keinen entgegen.
        return Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudDialogProvider>(1);
            builder.CloseComponent();
            builder.OpenComponent<Fortissimo.Web.Seiten.Verwaltung.EinzelprobeBearbeiten>(2);
            builder.AddAttribute(3, "Id", 55);
            builder.CloseComponent();
        });
    }

    private Bunit.TestDoubles.BunitNavigationManager Navigation() =>
        (Bunit.TestDoubles.BunitNavigationManager)Services.GetRequiredService<NavigationManager>();

    /// **Die Seite wird zuerst auf ihre echte Adresse gestellt.** Ohne das steht bUnits
    /// NavigationManager von Haus aus auf `http://localhost/` - also genau dort, wohin der
    /// Fehler sprang -, und der Test koennte "geblieben" und "auf die Wurzel gesprungen"
    /// gar nicht unterscheiden. Genau in dieser Falle steckte die erste Fassung dieses
    /// Tests: Sie war gruen, obwohl der Fehler noch drin war.
    [Test]
    public void Nach_dem_Speichern_bleibt_das_Formular_stehen()
    {
        var handler = new ApiHandler { Proben = [Probe()] };
        var cut = Formular(handler);
        cut.WaitForState(() => cut.FindAll("input[name=probenort]").Count == 1);

        cut.Find("input[name=probenort]").Change("Turnhalle");
        cut.Find("form.fs-einzelprobe button[type=submit]").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Patch));
        Assert.Multiple(() =>
        {
            Assert.That(Navigation().Uri, Does.EndWith("/einzelproben/55/bearbeiten"),
                        "das Speichern darf nicht navigieren");
            Assert.That(Navigation().Uri, Does.Not.Contain("/mein/"),
                        "Mein Bereich war der gemeldete Fehler");
        });
    }

    /// Und der Rueckweg ist trotzdem da - als eigener Knopf, der auf die REIHE dieser Probe
    /// fuehrt (71), nicht auf die Probenreihenliste.
    [Test]
    public void Das_Formular_bietet_den_Weg_zurueck_in_die_Reihe()
    {
        var handler = new ApiHandler { Proben = [Probe()] };
        var cut = Formular(handler);
        cut.WaitForState(() => cut.FindAll("input[name=probenort]").Count == 1);

        var wege = cut.FindAll("a").Select(a => a.GetAttribute("href")).ToList();
        Assert.That(wege, Does.Contain("/probenreihen/71"));
    }
}
