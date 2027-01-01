using MudBlazor;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using Bunit;
using Fortissimo.Shared.Ausruestungsgegenstaende;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class AusruestungTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<AusruestungsgegenstandDto> Stuecke { get; set; } = [];
        public List<StammdatenWertDto> Typen { get; set; } = [];
        public List<InstrumententypDto> Instrumententypen { get; set; } = [];
        public List<MitgliedDto> Mitglieder { get; set; } = [];
        public List<StammdatenWertDto> Dateikategorien { get; set; } = [new(9, 4, "Rechnung", 10, true)];
        public List<DateianhangDto> Dateien { get; set; } = [];
        public List<(HttpMethod Verfahren, string Adresse, string Rumpf)> Anfragen { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            var pfad = anfrage.RequestUri!.AbsolutePath;
            Anfragen.Add((anfrage.Method, anfrage.RequestUri.PathAndQuery, rumpf));

            // Vor der allgemeinen /stammdaten/-Zeile und vor dem Sammelzweig am Ende: Die
            // stehen dort seit 4b und beantworten JEDEN Stammdaten-Pfad mit den
            // Ausruestungstypen - die Kategorieliste der Dateiliste bekaeme sonst
            // "Uniformjacke" angeboten, und GET dateianhaenge kaeme als
            // List<AusruestungsgegenstandDto> zurueck.
            if (pfad.Contains("/stammdaten/dateikategorien"))
                return Antwort(Dateikategorien);
            if (pfad.Contains("dateianhaenge"))
                return Antwort(Dateien);
            if (pfad.Contains("/stammdaten/"))
                return Antwort(Typen);
            if (pfad.EndsWith("instrumententypen"))
                return Antwort(Instrumententypen);
            if (pfad.EndsWith("mitglieder"))
                return Antwort(Mitglieder);
            if (anfrage.Method != HttpMethod.Get)
                return Antwort(Stuecke.FirstOrDefault() ?? Stueck());
            return Antwort(Stuecke);
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    private static AusruestungsgegenstandDto Stueck(int id = 1, int typId = 5, int? instrumententypId = null,
        string? auspraegung = null, string? inventarnummer = "INV-1",
        DateTime? anschaffung = null, int? preisCent = 12000, int? mitgliedId = null,
        DateTime? ausgabe = null, bool ausgemustert = false) =>
        new(id, typId, instrumententypId, auspraegung, inventarnummer, anschaffung, preisCent, mitgliedId,
            ausgabe, ausgemustert, new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc));

    private static MitgliedDto Mitglied(int id, string vorname, string nachname) =>
        new(id, null, null, vorname, nachname, null, null, null, null, null, null, null, 1, null, null, null,
            null, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), true, true, null, null, null, false, [], []);

    private ApiHandler handler = null!;

    /// **Seit dem 2026-09-15 ist das Formular eine Seite, kein Dialog.** Die Tests rendern
    /// die Formularkomponente deshalb unmittelbar - dieselbe, die
    /// `/ausruestungsgegenstaende/{id}/bearbeiten` zeigt.
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Formular(AusruestungsgegenstandDto? stueck)
    {
        var typen = Auswahleintrag.Aus(handler.Typen, stueck?.AusruestungstypId, x => x.Id, x => x.Aktiv, x => x.Wert).ToList();
        var instrumente = Auswahleintrag.Aus(handler.Instrumententypen, stueck?.InstrumententypId, x => x.Id, x => x.Aktiv, x => x.Wert).ToList();
        var leute = handler.Mitglieder.Select(m => new Auswahleintrag(m.Id, $"{m.Vorname} {m.Nachname}")).ToList();
        return Render(b =>
        {
            b.OpenComponent<MudPopoverProvider>(0);
            b.CloseComponent();
            b.OpenComponent<MudDialogProvider>(1);
            b.CloseComponent();
            b.OpenComponent<AusruestungFormular>(2);
            b.AddAttribute(3, "Stueck", stueck);
            b.AddAttribute(4, "Typen", (IReadOnlyList<Auswahleintrag>)typen);
            b.AddAttribute(5, "Instrumententypen", (IReadOnlyList<Auswahleintrag>)instrumente);
            b.AddAttribute(6, "Mitglieder", (IReadOnlyList<Auswahleintrag>)leute);
            b.CloseComponent();
        });
    }

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler
        {
            Typen = [new(5, 3, "Uniformjacke", 10, true)],
            Instrumententypen = [new(7, "Flöte", 10, true, [])],
            Mitglieder = [Mitglied(11, "Lina", "Ahrens")],
        };
        Services.AddSingleton(ApiMit(handler));
    }

    /// Der Status ist nirgends gespeichert, er ergibt sich aus zwei Feldern - und die
    /// Reihenfolge der Pruefung entscheidet: Ein ausgemustertes Stueck, das noch bei jemandem
    /// liegt, ist ausgemustert, nicht ausgegeben.
    [TestCase(false, null, "Im Lager")]
    [TestCase(false, 11, "Ausgegeben")]
    [TestCase(true, null, "Ausgemustert")]
    [TestCase(true, 11, "Ausgemustert")]
    public void Der_Status_ergibt_sich_aus_Ausgabe_und_Ausmusterung(bool ausgemustert, int? mitgliedId, string erwartet)
    {
        handler.Stuecke = [Stueck(mitgliedId: mitgliedId, ausgemustert: ausgemustert)];

        var cut = MitDialogen<Ausruestung>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.That(cut.FindAll("tbody tr td")[3].TextContent.Trim(), Is.EqualTo(erwartet));
    }

    [Test]
    public void Loest_Typ_und_Mitglied_zu_Namen_auf()
    {
        handler.Stuecke = [Stueck(mitgliedId: 11)];

        var cut = MitDialogen<Ausruestung>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        var zeile = cut.Find("tbody tr").TextContent;
        Assert.That(zeile, Does.Contain("Uniformjacke"));
        Assert.That(zeile, Does.Contain("Lina Ahrens"));
    }

    /// Ein Kalenderdatum steht als UTC-Mitternacht in der Datenbank und wird ohne Umrechnung
    /// angezeigt. Eine falsche Umrechnung faellt an dieser Fixture nicht zwingend auf: Berlin
    /// liegt ganzjaehrig vor UTC, UTC-Mitternacht plus ein positiver Offset bliebe auf
    /// demselben Tag - "der Vortag" wie frueher hier behauptet stuende so nicht. Die echte
    /// Zusage gegen eine Zeitzonenverschiebung ist die Schreibrichtung,
    /// Das_Anschaffungsdatum_geht_als_UTC_Mitternacht_hinaus: Dort schiebt ein lokal
    /// gebautes Datum bei naiver Umrechnung tatsaechlich auf den Vortag zurueck.
    [Test]
    public void Zeigt_das_Anschaffungsdatum_ohne_Zeitzonenverschiebung()
    {
        handler.Stuecke = [Stueck(anschaffung: new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc))];

        var cut = MitDialogen<Ausruestung>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        // Die Spalte ist vorgabeweise verborgen - Umschalten() ist der gepruefte Pfad
        // dahinter (siehe SpalteEinblenden oben).
        SpalteEinblenden<AusruestungsgegenstandDto>(cut, "Anschaffungsdatum");

        cut.WaitForAssertion(() => Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("01.03.2026")));
    }

    [Test]
    public void Zeigt_den_Anschaffungspreis_als_deutschen_Eurobetrag()
    {
        handler.Stuecke = [Stueck(preisCent: 12000)];

        var cut = MitDialogen<Ausruestung>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        SpalteEinblenden<AusruestungsgegenstandDto>(cut, "Anschaffungspreis");

        cut.WaitForAssertion(() => Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("120,00 €")));
    }

    [Test]
    public void Ein_Zeilenklick_fuehrt_auf_die_Formularseite()
    {
        handler.Stuecke = [Stueck()];

        var cut = MitDialogen<Ausruestung>();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.That(cut.FindAll("form.fs-ausruestung"), Is.Empty, "Die Liste zeigt kein Formular.");

        cut.Find("tbody tr").Click();

        var navigation = (Bunit.TestDoubles.BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.EndWith("/ausruestungsgegenstaende/1/bearbeiten"));
    }

    /// Ein geleertes Feld muss als ausdrueckliches null hinausgehen (die Spalte ist nullbar),
    /// und der unveraenderte Rest darf gar nicht erst mitgehen.
    [Test]
    public void Ein_geleertes_Feld_geht_als_ausdrueckliches_null_hinaus()
    {
        handler.Stuecke = [Stueck()];

        var cut = Formular(handler.Stuecke.First());

        cut.Find("input[name=inventarnummer]").Change("");
        cut.Find("form.fs-ausruestung").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Patch), Is.True));
        var patch = handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Patch);
        Assert.That(patch.Adresse, Is.EqualTo("/api/ausruestungsgegenstaende/1"));
        Assert.That(patch.Rumpf, Does.Contain("\"inventarnummer\":null"));
        Assert.That(patch.Rumpf, Does.Not.Contain("ausruestungstypId"), "Der unveraenderte Typ darf nicht mitgehen.");
        // Die Fixture setzt einen Anschaffungspreis, der Dialog nicht - faellt die
        // Preis-Zeile in OnInitialized weg, ginge "anschaffungspreisCent":null mit und
        // loeschte ihn unbemerkt (Abschlusspruefung 4b, WICHTIG 1).
        Assert.That(patch.Rumpf, Does.Not.Contain("anschaffungspreisCent"), "Der unveraenderte Anschaffungspreis darf nicht mitgehen.");
    }

    /// Der eigentliche Zweck von Geldbetrag.VersucheCent: Der Server erwartet eine
    /// Ganzzahl in Cent, nicht den eingegebenen Text. Wortgleiches Gegenstueck zu
    /// TerminartenTests.Der_eingegebene_Eurobetrag_geht_als_Cent_hinaus (Aufgabe 5), mit
    /// demselben Helfer.
    [Test]
    public void Der_eingegebene_Anschaffungspreis_geht_als_Cent_hinaus()
    {
        handler.Stuecke = [Stueck(preisCent: 12000)];

        var cut = Formular(handler.Stuecke.First());

        cut.Find("input[name=preis]").Change("125,50");
        cut.Find("form.fs-ausruestung").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Patch), Is.True));
        var patch = handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Patch);
        Assert.That(patch.Rumpf, Does.Contain("\"anschaffungspreisCent\":12550"),
            "Der Betrag muss als Cent-Ganzzahl hinausgehen, nicht als Text.");
    }

    /// Ein Kalenderdatum gehoert als UTC-Mitternacht in die Datenbank (ZeitstempelKonvention,
    /// AlsKalendertag). MudDatePicker bindet ueber @bind-Date direkt auf das private Feld
    /// "anschaffungsdatum" - ein Reflexionszugriff darauf ist deshalb genau der Zustand, den
    /// eine ausgefuellte Eingabe hinterlaesst, ohne die Unwaegbarkeit einer getippten
    /// Texteingabe: Anders als Geldbetrag.VersucheCent (das de-DE fest verdrahtet) parst
    /// MudDatePicker im Editable-Modus ohne gesetztes Culture-Property nach der
    /// Umgebungskultur - ein getippter deutscher Datumstext waere je nach Testumgebung nicht
    /// zuverlaessig auswertbar. Speichern() liest das Feld anschliessend genauso wie bei
    /// **Geprueft wird jetzt die Navigation, nicht die Maske**: Seit dem
    /// 2026-09-15 oeffnet die Zeile keine Maske mehr, sondern fuehrt auf
    /// `/ausruestungsgegenstaende/{id}/bearbeiten`. Die Umrechnung des Datums steckt
    /// unveraendert im Formular - nur der Weg dorthin ist ein anderer.
    [Test]
    public void Die_Zeile_fuehrt_auf_die_Formularseite()
    {
        handler.Stuecke = [Stueck(anschaffung: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc))];

        var cut = MitDialogen<Ausruestung>();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        cut.Find("tbody tr").Click();

        var navigation = (Bunit.TestDoubles.BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.EndWith("/ausruestungsgegenstaende/1/bearbeiten"));
    }

    /// Der Ausruestungstyp ist der einzige Pflicht-Fremdschluessel (NOT NULL in Prisma).
    /// Ohne ihn antwortete der Server mit 400 - hier gemeldet, bevor die Anfrage hinausgeht.
    [Test]
    public void Ohne_Ausruestungstyp_wird_nicht_gespeichert()
    {
        var cut = Formular(null);

        cut.Find("form.fs-ausruestung").Submit();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Bitte einen Ausrüstungstyp auswählen.")));
        Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Post), Is.False);
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = MitDialogen<Ausruestung>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden.")));
    }

    /// Punkt (d) aus 4b, an seinem ersten Nutzer: Die Vorlage gibt dem Mitglieds-Auswahlfeld
    /// ein `zielHref` (ausruestungsgegenstaende/page.tsx:271). Dass `Auswahlfeld` einen
    /// Sprungknopf kann, pruefen die AuswahlfeldTests - hier steht die Verdrahtung: dass
    /// dieser Dialog ihn auch setzt, und zwar auf die Mitgliederroute.
    [Test]
    public void Das_Mitgliedsfeld_traegt_einen_Sprungknopf_zum_Mitglied()
    {
        handler.Stuecke = [Stueck(mitgliedId: 11)];

        var cut = Formular(handler.Stuecke.First());

        var knopf = cut.Find("form.fs-ausruestung a[aria-label='Lina Ahrens in neuem Tab öffnen']");
        Assert.That(knopf.GetAttribute("href"), Is.EqualTo("/mitglieder/11/bearbeiten"));
    }

    private static DateianhangDto Anhang(int id = 1, string name = "rechnung.pdf") =>
        new(id, name, "application/pdf", 2048, "key", 9, null,
            new DateTime(2026, 2, 1, 9, 0, 0, DateTimeKind.Utc),
            [new VerknuepfungZeileDto(500 + id, "Ausruestungsgegenstand", 1)]);

    /// Gegenstueck zu ausruestungsgegenstaende/page.tsx:295. Die Vorlage ueberschreibt die
    /// Karte dort mit "Dokumente", nicht mit "Dateianhaenge" - das wird uebernommen: Bei
    /// einem Ausruestungsgegenstand haengen Rechnung und Garantieschein daran, keine Noten.
    // **Drei Tests sind hier am 2026-09-15 entfallen**: Sie prueften den Knopf "Dokumente"
    // im Formulardialog und den dadurch geoeffneten zweiten Dialog. Seit das Formular eine
    // Seite ist, gibt es den Knopf nicht mehr - die Dokumente stehen als eigener Abschnitt
    // auf `/ausruestungsgegenstaende/{id}/bearbeiten`.

}
