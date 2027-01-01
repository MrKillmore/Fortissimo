using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Erziehungsberechtigungen;
using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Instrumentenzuordnungen;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Probenreihen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Shared.Statistik;
using Fortissimo.Shared.Zusagen;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Seiten.Verwaltung;
using Fortissimo.Web.Tests.Bausteine;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class MitgliedBearbeitenTests : SeitenTestBasis
{
    /// Ein Handler, der alle Endpunkte der Detailseite bedient. Die Stammdaten-Antworten
    /// tragen je den Wert, den die Fixture setzt - sonst zeigte das Auswahlfeld eine
    /// Raute mit Zahl statt eines Namens, und der Vorbelegungs-Test pruefte nichts.
    private sealed class ApiHandler : HttpMessageHandler
    {
        public MitgliedDto Eines { get; set; } = Mitglied();
        public List<InstrumentenzuordnungDto> Zuordnungen { get; set; } = [];
        public List<ErziehungsberechtigungDto> Eltern { get; set; } = [];
        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];

        /// Gesetzt heisst: Die Antwort auf das einzelne Mitglied kommt erst nach einem
        /// Schlag, nicht synchron. Ohne das kommt OnParametersSetAsync mit einer bereits
        /// abgeschlossenen Aufgabe zurueck, die Seite rendert nie mit `laeuft = true`, die
        /// Reiterleiste verlaesst den Renderbaum nie - und ein Test ueber den gemerkten
        /// Reiter waere in beide Richtungen gruen (wortgleich zu KundeBearbeitenTests).
        public bool Langsam { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));
            var pfad = anfrage.RequestUri!.AbsolutePath;

            // Je Kategorie ZWEI Werte, und der Fixture-Wert ist immer der ZWEITE (siehe
            // `Werte`). Sonst waere jeder Fixture-Wert zwangslaeufig "der erste der Liste"
            // und die Probe auf die Fixture-Regel nicht auswertbar.
            if (pfad.Contains("/stammdaten/anreden")) return Antwort(Werte(81, "Herr", 82, "Frau"));
            if (pfad.Contains("/stammdaten/geschlecht")) return Antwort(Werte(91, "männlich", 92, "weiblich"));
            if (pfad.Contains("/stammdaten/mitgliedsstatus")) return Antwort(Werte(6, "aktiv", 7, "passiv"));
            if (pfad.Contains("/stammdaten/register-stimmlagen")) return Antwort(Werte(31, "Trommel", 32, "Fanfare"));
            if (pfad.Contains("/stammdaten/jackengroessen")) return Antwort(Werte(41, "50", 42, "52"));
            // Aemter (seit dem 2026-09-15): zwei Eintraege, Fixture-Wert ist der zweite.
            if (pfad.Contains("/stammdaten/aemter")) return Antwort(Werte(61, "Kassenwart", 62, "Ausbilder"));
            if (pfad.Contains("/stammdaten/hosengroessen")) return Antwort(Werte(51, "48", 52, "50"));
            if (pfad.Contains("/stammdaten/vortragsarten")) return Antwort(Werte(52, "Marsch", 53, "Konzert"));
            if (pfad.Contains("/stammdaten/dateikategorien")) return Antwort(Werte(60, "Noten", 61, "Dokument"));
            // Auch hier zwei Eintraege und der Fixture-Wert als zweiter: Probenreihe 9 von
            // {8, 9}, Instrumententyp 72 von {71, 72} (Fixture-Regel (a), Befund S2-6).
            if (pfad.EndsWith("probenreihen"))
                return Antwort(new List<ProbenreiheDto>
                {
                    new(8, "Nachwuchs", 2, "18:00", "19:00", "Vereinsheim", 5, true),
                    new(9, "Hauptorchester", 3, "19:30", "21:00", "Vereinsheim", 10, true),
                });
            if (pfad.EndsWith("instrumententypen"))
                return Antwort(new List<InstrumententypDto>
                {
                    new(71, "Flöte", 5, true, [new(71, 53)]),
                    new(72, "Trommel", 10, true, [new(72, 53)]),
                });
            if (pfad.EndsWith("/instrumentenzuordnungen")) return Antwort(Zuordnungen);
            // Die beiden Reiter aus Aufgabe 7. Sie tragen hier keine Zusicherung - ohne
            // eigene Zweige fiele ihre Anfrage aber auf das einzelne Mitglied durch und
            // beide Reiter zeigten eine Fehlermeldung statt ihres Inhalts.
            if (pfad.EndsWith("/zusagen")) return Antwort(new List<ZusageMitTerminDto>());
            if (pfad.Contains("/statistik/mitglied/"))
                return Antwort(new MitgliedZusageStatistikDto(0, 0, 0, 0, 0, 0, null, null, 0, []));
            if (pfad.EndsWith("/erziehungsberechtigte")) return Antwort(Eltern);
            if (pfad.Contains("dateianhaenge")) return Antwort(new List<DateianhangDto>());
            if (pfad.EndsWith("mitglieder")) return Antwort(new List<MitgliedDto> { Eines });
            if (Langsam) await Task.Yield();
            return Antwort(Eines);
        }

        /// ZWEI Werte je Kategorie, und der Fixture-Wert ist der zweite.
        ///
        /// SABOTAGE, gegen die eine einelementige Fassung gruen bliebe: Traete
        /// `Auswahlfeld`/`MudAutocomplete` je in den Zustand "genau ein Eintrag =&gt;
        /// vorbelegen" (durch `CoerceValue`, `ResetValueOnEmptyText` oder eine spaetere
        /// Bequemlichkeitsaenderung), zeigte das Feld "passiv" auch voellig OHNE
        /// Vorbelegung - `Das_Formular_ist_vorbelegt` bliebe gruen. Vor allem aber waere die
        /// Probe auf die Fixture-Regel damit nicht auswertbar: Die Regel verlangt woertlich
        /// "bei Auswahlfeldern keine Id, die zufaellig die erste der Liste ist".
        private static List<StammdatenWertDto> Werte(int idA, string a, int idB, string b) =>
            [new(idA, 1, a, 10, true), new(idB, 1, b, 20, true)];

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(int id = 4) =>
        Render(b =>
        {
            b.OpenComponent<MudPopoverProvider>(0);
            b.CloseComponent();
            b.OpenComponent<MudDialogProvider>(1);
            b.CloseComponent();
            b.OpenComponent<MitgliedBearbeiten>(2);
            b.AddAttribute(3, nameof(MitgliedBearbeiten.Id), id);
            b.CloseComponent();
        });

    /// Fixture-Regel (Punkt (a) aus 4b): Jedes Feld traegt einen Wert, den ein leeres
    /// Formular nicht haette - kein null, kein "", kein false; NimmtAnSpielterminenTeil
    /// steht auf false (die Vorbelegung des leeren Formulars ist true), und **jedes**
    /// Nachschlagefeld traegt die ZWEITE Id seiner Liste, nie die erste (siehe
    /// `ApiHandler.Werte`): Anrede 82 von {81, 82}, Geschlecht 92 von {91, 92},
    /// Mitgliedsstatus 7 von {6, 7}, Register 32 von {31, 32}, Jacke 42 von {41, 42},
    /// Hose 52 von {51, 52}.
    private static MitgliedDto Mitglied() =>
        new(4, "M4", 82, "Lina", "Ahrens", 92, new DateTime(2009, 3, 14, 0, 0, 0, DateTimeKind.Utc),
            "Deichweg 3", "28199", "Bremen", "0421 123456", "lina@example.org",
            7, new DateTime(2018, 8, 1, 0, 0, 0, DateTimeKind.Utc), null, 32, null,
            new DateTime(2018, 8, 1, 0, 0, 0, DateTimeKind.Utc), false, true, null, 42, 52, true,
            [], [new ProbenreiheZeileDto(4, 9)]);

    [Test]
    public void Der_Name_steht_als_Ueberschrift()
    {
        var cut = Seite();

        cut.WaitForState(() => cut.Find("h1").TextContent.Contains("Ahrens"));
        Assert.That(cut.Find("h1").TextContent.Trim(), Is.EqualTo("Lina Ahrens"));
    }

    /// Muster C: Jeder Reiter fuehrt in ein gefuelltes tabpanel, und nur das aktive Panel
    /// steht im DOM. Seit Aufgabe 7 sind es fuenf: Stammdaten, Erziehungsberechtigte,
    /// Zusagen, Statistik, Dateien.
    [Test]
    public void Die_Reiter_fuehren_in_gefuellte_Panels()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1);

        // Sechs seit dem 2026-09-15: "Mitwirkung" ist dazugekommen.
        Assert.That(cut.FindAll("[role=tab]"), Has.Count.EqualTo(6));
        Assert.That(cut.Find("[role=tabpanel]").TextContent.Trim(), Is.Not.Empty);
        Assert.That(cut.FindAll("form.fs-mitglied"), Has.Count.EqualTo(1));

        // Ueber ALLE sechs Reiter, nicht nur ueber den aktiven (Befund B3 bei der
        // Kundenseite): Ein inhaltsleeres Panel ist fuer ein Vorleseprogramm eine
        // Sackgasse, und es faellt nur auf, wenn jeder Reiter einmal geoeffnet wird.
        for (var reiter = 0; reiter < 6; reiter++)
        {
            cut.FindAll("[role=tab]")[reiter].Click();
            cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1
                                   && cut.Find("[role=tabpanel]").TextContent.Trim().Length > 0);
            Assert.That(cut.FindAll("[role=tabpanel]"), Has.Count.EqualTo(1),
                $"Reiter {reiter}: nur das aktive Panel gehoert in den DOM.");
        }
    }

    /// Die Instrumentenzuordnungen stehen im ERSTEN Reiter, unter dem Formular - genau wie
    /// in der Vorlage. Sie sind damit sofort sichtbar, ohne einen Reiter zu oeffnen.
    ///
    /// Geprueft wird die VOLLE Adresse, nicht nur ihr Ende: Ein fest verdrahtetes
    /// MitgliedId="1" am Reiter traefe `EndsWith("/instrumentenzuordnungen")` genauso und
    /// zeigte die Instrumente eines fremden Mitglieds unter dem Namen des aufgeschlagenen
    /// (Befund B1 der Nachpruefung). Dieselbe Zusicherung wie bei Erziehungsberechtigten
    /// und Dateien.
    [Test]
    public void Die_Instrumente_stehen_im_ersten_Reiter_unter_dem_Formular()
    {
        var cut = Seite();

        cut.WaitForState(() => cut.FindAll("form.fs-zuordnung-neu").Count == 1);
        Assert.That(handler.Anfragen.Any(a => a.A.EndsWith("/instrumentenzuordnungen")), Is.True);
        Assert.That(handler.Anfragen.Last(a => a.A.EndsWith("/instrumentenzuordnungen")).A,
            Is.EqualTo("/api/mitglieder/4/instrumentenzuordnungen"));
    }

    /// Die Zusagen kommen erst beim Oeffnen des dritten Reiters - und zwar die des
    /// AUFGESCHLAGENEN Mitglieds. Beides war ungeprueft (Befund B1): Ein
    /// MitgliedId="1" am Reiter blieb gruen, und damit ginge auch ein Anwesenheitshaken
    /// aus diesem Reiter an die falsche Person (MitgliedZusagen.AnwesenheitSetzen nimmt
    /// genau dieses MitgliedId).
    [Test]
    public void Die_Zusagen_werden_erst_bei_Aktivierung_geladen()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1);
        Assert.That(handler.Anfragen.Any(a => a.A.EndsWith("/zusagen")), Is.False);

        cut.FindAll("[role=tab]")[3].Click();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.A.EndsWith("/zusagen")));
        Assert.That(handler.Anfragen.Last(a => a.A.EndsWith("/zusagen")).A,
            Is.EqualTo("/api/mitglieder/4/zusagen"));
    }

    /// Und die Statistik erst beim Oeffnen des vierten - ebenfalls zu diesem Mitglied.
    [Test]
    public void Die_Statistik_wird_erst_bei_Aktivierung_geladen()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1);
        Assert.That(handler.Anfragen.Any(a => a.A.Contains("/statistik/mitglied/")), Is.False);

        cut.FindAll("[role=tab]")[4].Click();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.A.Contains("/statistik/mitglied/")));
        Assert.That(handler.Anfragen.Last(a => a.A.Contains("/statistik/mitglied/")).A,
            Is.EqualTo("/api/statistik/mitglied/4"));
    }

    /// Die Erziehungsberechtigten werden erst beim Oeffnen ihres Reiters geholt.
    [Test]
    public void Die_Erziehungsberechtigten_werden_erst_bei_Aktivierung_geladen()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1);
        Assert.That(handler.Anfragen.Any(a => a.A.Contains("erziehungsberechtigte")), Is.False);

        cut.FindAll("[role=tab]")[2].Click();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.A.Contains("erziehungsberechtigte")));
        Assert.That(handler.Anfragen.Last(a => a.A.Contains("erziehungsberechtigte")).A,
            Is.EqualTo("/api/mitglieder/4/erziehungsberechtigte"));
    }

    /// Und die Dateien erst beim Oeffnen des fuenften Reiters - mitgeprueft ist die
    /// Verdrahtung EntityType/EntityId: ein fest verdrahtetes EntityId="1" faellt an der
    /// Adresse auf.
    [Test]
    public void Die_Dateien_werden_erst_bei_Aktivierung_geladen()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1);
        Assert.That(handler.Anfragen.Any(a => a.A.Contains("dateianhaenge")), Is.False);

        cut.FindAll("[role=tab]")[5].Click();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.A.Contains("dateianhaenge")));
        Assert.That(handler.Anfragen.Last(a => a.A.Contains("dateianhaenge")).A,
            Is.EqualTo("/api/dateianhaenge?entityType=Mitglied&entityId=4"));
    }

    /// Beim Blaettern zum naechsten Mitglied sprang die Kundenseite auf Reiter 0 zurueck -
    /// `laeuft = true` nimmt in OnParametersSetAsync die ganze Reiterleiste kurz aus dem
    /// Renderbaum. Hier stehen seit Aufgabe 7 fuenf Reiter; der gemerkte Reiter zahlt sich
    /// entsprechend oefter aus.
    [Test]
    public void Beim_Blaettern_bleibt_der_gewaehlte_Reiter_stehen()
    {
        // Ohne die beiden Provider: Dieser Test braucht sie nicht, und nur als eigene
        // Wurzel laesst sich die Komponente mit einem neuen Routenparameter erneut rendern -
        // genau das, was ein Klick auf "nächster Eintrag" tut (derselbe Komponentenbaum,
        // neue Id; kein neues Montieren).
        var cut = Render<MitgliedBearbeiten>(p => p.Add(s => s.Id, 4));
        cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1);
        cut.FindAll("[role=tab]")[2].Click();
        cut.WaitForState(() => handler.Anfragen.Any(a => a.A.Contains("erziehungsberechtigte")));

        handler.Langsam = true;
        cut.Render(p => p.Add(s => s.Id, 40));

        // WaitForState und nicht WaitForAssertion: NUnit merkt sich eine fehlgeschlagene
        // Zusicherung auch dann, wenn bUnit sie abfaengt und die Pruefung wiederholt.
        cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1
                               && handler.Anfragen.Any(a => a.A == "/api/mitglieder/40/erziehungsberechtigte"));

        Assert.That(cut.Find("[role=tab][aria-selected=true]").TextContent.Trim(),
            Is.EqualTo("Erziehungsberechtigte"),
            "Wer im Reiter Erziehungsberechtigte blaettert, soll dort bleiben.");
    }

    [Test]
    public void Das_Formular_ist_vorbelegt()
    {
        var cut = Seite();

        cut.WaitForState(() => cut.FindAll("form.fs-mitglied").Count == 1);
        Assert.That(cut.Find("input[name=vorname]").GetAttribute("value"), Is.EqualTo("Lina"));
        Assert.That(cut.Find("input[name=nachname]").GetAttribute("value"), Is.EqualTo("Ahrens"));
        Assert.That(cut.Find("input[name=mitgliedsnummer]").GetAttribute("value"), Is.EqualTo("M4"));
        // Eintrittsdatum der Fixture ist der 01.08.2018; das Austrittsfeld ist leer, weil das
        // Mitglied nicht ausgetreten ist. Beide Felder gibt es im Formular erst seit dem
        // 2026-09-15 - die API kannte sie laengst.
        Assert.That(cut.Find("input[name=eintrittsdatum]").GetAttribute("value"), Does.Contain("2018"));
        // Leer heisst bei MudDatePicker: gar kein value-Attribut am Eingabefeld.
        Assert.That(cut.Find("input[name=austrittsdatum]").GetAttribute("value"), Is.Null.Or.Empty);
        cut.WaitForState(() => cut.Find("input[name=mitgliedsstatus]").GetAttribute("value") == "passiv");
    }

    /// Ein gesetztes Austrittsdatum ist die einzige Stelle, an der "ausgetreten" festgemacht
    /// wird - bis zum 2026-09-15 liess es sich in der Oberflaeche gar nicht setzen.
    [Test]
    public void Das_Austrittsdatum_geht_als_Aenderung_hinaus()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-mitglied").Count == 1);
        cut.WaitForState(() => cut.Find("input[name=mitgliedsstatus]").GetAttribute("value") == "passiv");

        cut.Find("input[name=austrittsdatum]").Change("30.09.2026");
        cut.Find("form.fs-mitglied").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        var patch = handler.Anfragen.Last(a => a.V == HttpMethod.Patch);
        Assert.Multiple(() =>
        {
            Assert.That(patch.R, Does.Contain("\"austrittsdatum\":\"2026-09-30"));
            // Das Eintrittsdatum hat niemand angefasst - es darf nicht mitgehen, sonst
            // schriebe jedes Speichern Felder neu, die unveraendert sind.
            Assert.That(patch.R, Does.Not.Contain("eintrittsdatum"));
        });
    }

    /// Der Kern der Fixture-Regel. NimmtAnSpielterminenTeil ist in der Fixture false, im
    /// leeren Formular true - faellt das Vorbelegen aus, geht es als true mit und der Test
    /// wird rot.
    [Test]
    public void Nur_das_geaenderte_Feld_geht_hinaus()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-mitglied").Count == 1);
        cut.WaitForState(() => cut.Find("input[name=mitgliedsstatus]").GetAttribute("value") == "passiv");

        cut.Find("input[name=mitgliedsnummer]").Change("M104");
        cut.Find("form.fs-mitglied").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        var patch = handler.Anfragen.Last(a => a.V == HttpMethod.Patch);
        Assert.That(patch.A, Is.EqualTo("/api/mitglieder/4"));
        Assert.That(patch.R, Does.Contain("\"mitgliedsnummer\":\"M104\""));
        Assert.That(patch.R, Does.Not.Contain("vorname"));
        Assert.That(patch.R, Does.Not.Contain("nachname"));
        Assert.That(patch.R, Does.Not.Contain("anredeId"));
        Assert.That(patch.R, Does.Not.Contain("geschlechtId"));
        Assert.That(patch.R, Does.Not.Contain("geburtsdatum"));
        Assert.That(patch.R, Does.Not.Contain("mitgliedsstatusId"));
        Assert.That(patch.R, Does.Not.Contain("registerId"));
        Assert.That(patch.R, Does.Not.Contain("probenreiheId"));
        Assert.That(patch.R, Does.Not.Contain("nimmtAnSpielterminenTeil"));
        Assert.That(patch.R, Does.Not.Contain("jackengroesseId"));
        Assert.That(patch.R, Does.Not.Contain("hosengroesseId"));
    }

    /// Der Anlege-Pfad ist vorbildlich abgedeckt (MitgliedNeuTests: Nutzdaten, Sprungziel,
    /// Erfolgsmeldung) - der Bearbeiten-Pfad war es nicht: Ein Speichern, das den Benutzer
    /// wortlos stehen laesst oder woandershin schickt, traf keinen Test (Befund B5 der
    /// Nachpruefung). Genau die Luecke, die bei Musikstueck und Kunde schon einmal
    /// zugeschlagen hatte.
    [Test]
    public void Nach_dem_Speichern_meldet_es_sich_und_bleibt_stehen()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-mitglied").Count == 1);

        cut.Find("input[name=mitgliedsnummer]").Change("M104");
        cut.Find("form.fs-mitglied").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        Assert.Multiple(() =>
        {
            Assert.That(snackbar.ShownSnackbars.Select(s => s.Message?.ToString()),
                Has.Some.EqualTo("Mitglied gespeichert."));
            // **Kein Sprung in die Liste** (Nutzer am 2026-09-19: "das Speichern sollte
                // einen nicht direkt dorthin zurueckfuehren"). Wer weiterarbeiten will,
                // bleibt stehen; zurueck fuehrt der Pfeil oben im Formular.
                Assert.That(Services.GetRequiredService<NavigationManager>().Uri,
                    Does.Not.EndWith("/mitglieder"));
        });
    }

    /// Die andere Haelfte der Feld&lt;T&gt;-Semantik: Ein ausdruecklich GELEERTES Feld muss
    /// als `null` hinausgehen - sonst loescht der Benutzer die Mitgliedsnummer, speichert,
    /// und sie steht weiterhin in der Datenbank (Befund B9 der Nachpruefung).
    /// `Nur_das_geaenderte_Feld_geht_hinaus` deckt nur die eine Haelfte ab ("was sich nicht
    /// geaendert hat, geht nicht hinaus"). Kunde und Musikstueck haben diesen Test bereits.
    [Test]
    public void Ein_geleertes_Feld_geht_als_ausdrueckliches_null_hinaus()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-mitglied").Count == 1);
        Assert.That(cut.Find("input[name=mitgliedsnummer]").GetAttribute("value"), Is.EqualTo("M4"),
            "Anfangszustand: die Mitgliedsnummer ist gefuellt.");

        cut.Find("input[name=mitgliedsnummer]").Change("");
        cut.Find("form.fs-mitglied").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        Assert.That(handler.Anfragen.Last(a => a.V == HttpMethod.Patch).R,
            Does.Contain("\"mitgliedsnummer\":null"));
    }

    /// Das Geburtsdatum ist ein Kalendertag und gehoert als UTC-Mitternacht hinaus - ein
    /// lokal gebauter Wert wanderte sonst je nach Zeitzone einen Tag zurueck. Der Zugriff
    /// per Reflexion auf das gebundene Feld ist derselbe Weg wie in
    /// AusruestungTests.Das_Anschaffungsdatum_geht_als_UTC_Mitternacht_hinaus, und aus
    /// demselben Grund: MudDatePicker parst im Editable-Modus nach der Umgebungskultur.
    [Test]
    public void Das_Geburtsdatum_geht_als_UTC_Mitternacht_hinaus()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-mitglied").Count == 1);

        var formular = cut.FindComponent<MitgliedFormular>();
        var feld = typeof(MitgliedFormular).GetField("geburtsdatum",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        feld.SetValue(formular.Instance, new DateTime(2009, 3, 15, 0, 0, 0, DateTimeKind.Local));

        cut.Find("form.fs-mitglied").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        Assert.That(handler.Anfragen.Last(a => a.V == HttpMethod.Patch).R,
            Does.Contain("\"geburtsdatum\":\"2009-03-15T00:00:00Z\""));
    }

    [Test]
    public void Mit_gemerkter_Liste_blaettert_er_darin()
    {
        var speicher = new ReihenfolgespeicherFake();
        speicher.Stand["mitglieder"] = [2, 4, 9];
        Services.AddSingleton<IReihenfolgespeicher>(speicher);

        var cut = Seite();

        cut.WaitForState(() => cut.Markup.Contains("2 / 3"));
        Assert.That(cut.Find("a[aria-label='Vorheriger Eintrag']").GetAttribute("href"),
            Is.EqualTo("/mitglieder/2/bearbeiten"));
    }
}
