using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Probenreihen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Seiten.Verwaltung;
using Fortissimo.Web.Tests.Bausteine;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class MitgliederTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<MitgliedDto> Mitglieder { get; set; } = [];
        /// "passiv" steht hier VOR "aktiv" (niedrigere Sortierung), damit der Fixture-Wert
        /// der Mitglieder - 3 = "aktiv" - der ZWEITE der Liste ist. Das ist die
        /// Fixture-Regel (a), und der Mitgliedsstatus war die einzige Stelle des Moduls,
        /// an der sie verletzt war: Mit "aktiv" an erster Stelle durfte `StatusText` die
        /// Id ganz ignorieren (`status.FirstOrDefault()?.Wert`) und blieb gruen
        /// (Befund B2 der Nachpruefung). Ueber die Ids wird nichts umgestellt - die
        /// Filterzaehler haengen an ihnen, "passiv" bleibt die 7.
        public List<StammdatenWertDto> Status { get; set; } =
            [new(7, 2, "passiv", 10, true), new(3, 2, "aktiv", 20, true)];
        public List<StammdatenWertDto> Register { get; set; } =
            [new(30, 4, "Flöte", 5, true), new(31, 4, "Trommel", 10, true)];
        // Die vier Listen fuer die nachgetragenen Zusatzspalten (Anrede, Geschlecht,
        // Jacken- und Hosengroesse). Je zwei Eintraege, und der Fixture-Wert ist jeweils
        // der ZWEITE - sonst traefe auch ein Griff in die falsche Liste zufaellig richtig
        // (Fixture-Regel (a)).
        public List<StammdatenWertDto> Anreden { get; set; } =
            [new(81, 1, "Herr", 10, true), new(82, 1, "Frau", 20, true)];
        public List<StammdatenWertDto> Geschlechter { get; set; } =
            [new(91, 2, "männlich", 10, true), new(92, 2, "weiblich", 20, true)];
        public List<StammdatenWertDto> Jackengroessen { get; set; } =
            [new(41, 5, "48", 10, true), new(42, 5, "50", 20, true)];
        public List<StammdatenWertDto> Hosengroessen { get; set; } =
            [new(51, 6, "M", 10, true), new(52, 6, "L", 20, true)];
        // Auch hier zwei Eintraege, und der Fixture-Wert ist der zweite: Bei einer
        // einelementigen Liste waere der einzige Wert immer zugleich der erste, und ein
        // Griff in die falsche Liste faende zufaellig das Richtige.
        public List<ProbenreiheDto> Probenreihen { get; set; } =
        [
            new(8, "Anfängergruppe", 2, "18:00", "19:00", "Vereinsheim", 5, true),
            new(9, "Hauptorchester", 3, "19:30", "21:00", "Vereinsheim", 10, true),
        ];

        /// Dieselbe Regel wie oben: zwei Eintraege, der Fixture-Wert ist der zweite.
        public List<StammdatenWertDto> Aemter { get; set; } =
            [new(61, 11, "Kassenwart", 10, true), new(62, 11, "Ausbilder", 20, true)];

        /// Nebenlaeufige Anfragen: `List<T>.Add` ist nicht threadsicher, und die acht
        /// Abfragen der Seite starten gleichzeitig. Die Sperre kostet hier nichts.
        public List<string> Adressen { get; } = [];

        /// Laesst GENAU EINE der acht Adressen scheitern - fuer die Probe, dass der Ausfall
        /// einer Stammdatenliste die Mitgliederliste nicht umbringt.
        public string? ScheitertBei { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            lock (Adressen) Adressen.Add(anfrage.RequestUri!.PathAndQuery);
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (ScheitertBei is { } fehlt && pfad.Contains(fehlt))
                throw new HttpRequestException("Verbindung fehlgeschlagen");
            if (pfad.Contains("/stammdaten/mitgliedsstatus")) return Task.FromResult(Antwort(Status));
            if (pfad.Contains("/stammdaten/register-stimmlagen")) return Task.FromResult(Antwort(Register));
            if (pfad.Contains("/stammdaten/anreden")) return Task.FromResult(Antwort(Anreden));
            if (pfad.Contains("/stammdaten/geschlecht")) return Task.FromResult(Antwort(Geschlechter));
            if (pfad.Contains("/stammdaten/jackengroessen")) return Task.FromResult(Antwort(Jackengroessen));
            if (pfad.Contains("/stammdaten/hosengroessen")) return Task.FromResult(Antwort(Hosengroessen));
            if (pfad.Contains("/stammdaten/aemter")) return Task.FromResult(Antwort(Aemter));
            if (pfad.EndsWith("probenreihen")) return Task.FromResult(Antwort(Probenreihen));
            return Task.FromResult(Antwort(Mitglieder));
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    /// Die Reihenfolge der 26 Stellen folgt `MitgliedDto` (MitgliederDtos.cs:9-14):
    /// Id, Mitgliedsnummer, AnredeId, Vorname, Nachname, GeschlechtId, Geburtsdatum,
    /// Strasse, Plz, Ort, Telefon, Email, MitgliedsstatusId, Eintritt, Austritt, RegisterId,
    /// UserId, CreatedAt, NimmtAnSpielterminenTeil, BenachrichtigungPerEmail, AltId,
    /// JackengroesseId, HosengroesseId, Minderjaehrig, Aemter, Probenreihen.
    private static MitgliedDto Mitglied(int id, string nachname, int statusId = 3,
        bool spieltermine = true, DateTime? austritt = null, int? registerId = 31, int? probenreiheId = 9,
        int? amtId = null) =>
        new(id, $"M{id}", 82, "Lina", nachname, 92, null, null, null, null, null, null,
            statusId, null, austritt, registerId, null,
            new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), spieltermine, true, null, 42, 52, false,
            amtId is { } a ? [new AmtZeileDto(id, a)] : [],
            probenreiheId is { } p ? [new ProbenreiheZeileDto(id, p)] : []);

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler
        {
            Mitglieder =
            [
                Mitglied(1, "Ahrens"),
                Mitglied(2, "Bruns", statusId: 7, spieltermine: false),
                Mitglied(3, "Cordes", austritt: new DateTime(2020, 5, 1, 0, 0, 0, DateTimeKind.Utc)),
            ],
        };
        Services.AddSingleton(ApiMit(handler));
    }

    /// Vorbelegt ist der ERSTE Mitgliedsstatus (Nutzer am 2026-09-19: "der erste Eintrag aus
    /// Mitgliedsstatus soll die Vorbelegung sein"). "Alle" steht im Feld zur Wahl, ist aber
    /// nicht der Ausgangspunkt.
    ///
    /// Im Aufbau dieser Klasse ist der erste Status "passiv" (Id 7) - den trägt nur Bruns.
    [Test]
    public void Vorbelegt_ist_der_erste_Mitgliedsstatus()
    {
        var cut = MitDialogen<Mitglieder>();

        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("Bruns"));

        var feld = cut.FindComponents<Auswahlfeld>().Single(f => f.Instance.Name == "mitgliedsstatus");
        Assert.That(feld.Instance.Wert, Is.EqualTo(7));
    }

    /// "Alle" bleibt wählbar - sonst käme man an den vollen Bestand nicht heran.
    [Test]
    public void Ueber_Alle_kommt_der_ganze_Bestand()
    {
        var cut = MitDialogen<Mitglieder>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        AlleZeigen(cut);

        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);
    }

    /// **Der Ruecksprung auf die gemerkte Seite - hier, im echten Aufbau der Seite.**
    ///
    /// Der Baustein-Test in `ListenstandTests` deckte das nicht auf: Dort bekommt die
    /// Tabelle ihre Zeilen sofort und unveraendert. Hier steht sie in einem `Ladezustand`
    /// und bekommt sie aus einer gefilterten Liste, die bei jedem Rendern neu entsteht -
    /// und genau darin lag der Unterschied (Nutzerbefund vom 2026-09-19: "wenn ich auf
    /// Seite 2 bin ... lande ich wieder auf der ersten Seite").
    [Test]
    public void Die_gemerkte_Seite_gilt_auch_auf_der_Mitgliederseite()
    {
        handler.Mitglieder = [.. Enumerable.Range(1, 60).Select(i => Mitglied(i, $"Person {i:00}"))];
        var stand = new ListenstandspeicherFake();
        stand.Setze("mitglieder", new Listenstand(Seite: 1, Vorauswahl: "3"));
        Services.AddSingleton<IListenstandspeicher>(stand);

        var cut = MitDialogen<Mitglieder>();

        cut.WaitForState(() => cut.FindAll("tbody tr").Count > 0);
        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(25), "zweite Seite, voll");
        Assert.That(cut.FindAll("tbody tr")[0].TextContent, Does.Contain("Person 26"),
                    "die 26. Zeile steht oben auf der zweiten Seite");
    }

    /// **Der gemerkte Stand schlägt die Vorbelegung.** Wer aus einem Mitglied zurückkommt,
    /// soll seine Auswahl wiederfinden - nicht die Vorgabe, die sie überschriebe.
    [Test]
    public void Ein_gemerkter_Status_schlaegt_die_Vorbelegung()
    {
        var stand = new ListenstandspeicherFake();
        stand.Setze("mitglieder", new Listenstand(Vorauswahl: "3"));
        Services.AddSingleton<IListenstandspeicher>(stand);

        var cut = MitDialogen<Mitglieder>();

        // Status 3 tragen Ahrens und Cordes - nicht der vorbelegte 7.
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);
        Assert.That(cut.Markup, Does.Not.Contain("Bruns"));
    }

    /// Die Wahl im Statusfeld wechselt die Liste.
    ///
    /// Seit dem 2026-09-19 gibt es dafür keine Schalterreihe mehr (Nutzer: "bei den
    /// Mitgliedern möchte ich die Buttons für die Selektion nicht mehr"). Geprüft wird über
    /// den Rückruf des Auswahlfelds, nicht durch Klicks im Aufklappmenü: Das wäre ein Test
    /// über MudBlazors Markup statt über unsere Verdrahtung.
    [Test]
    public void Die_Wahl_im_Statusfeld_wechselt_die_Liste()
    {
        handler.Status = [new(3, 2, "aktiv", 10, true), new(7, 2, "passiv", 20, true)];

        var cut = MitDialogen<Mitglieder>();
        // Vorbelegt ist hier der erste Status 3 - den tragen Ahrens und Cordes.
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        // Status 7 tragen nur Bruns.
        StatusWaehlen(cut, 7);

        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("Bruns"));
    }

    /// Zeigt ALLE Mitglieder, unabhängig von der Vorbelegung.
    ///
    /// Seit dem 2026-09-19 ist der erste Mitgliedsstatus vorbelegt - welche Zeilen dann
    /// dastehen, hängt an den Statuswerten des jeweiligen Tests. Tests, die etwas ganz
    /// anderes prüfen (Spalten, Druck, Zeilenklick), werden damit unabhängig davon: Sie
    /// stellen auf "Alle" und rechnen mit dem vollen Bestand.
    private static void AlleZeigen(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut) =>
        StatusWaehlen(cut, 0);

    /// Meldet der Seite die Wahl eines Status - so, wie das Auswahlfeld es tut.
    private static void StatusWaehlen(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut, int statusId)
    {
        var feld = cut.FindComponents<Auswahlfeld>().Single(f => f.Instance.Name == "mitgliedsstatus");
        cut.InvokeAsync(() => feld.Instance.WertChanged.InvokeAsync(statusId)).Wait();
    }

    /// MitgliedDto traegt nur Ids - sieben Spalten muessen ueber die jeweiligen Stammdaten
    /// aufgeloest werden, sonst stuenden dort Zahlen.
    ///
    /// Jeder Wert haengt an seiner Spalte, gebunden ueber `data-label`, das `MudTd` aus
    /// `Spalte.Titel` schreibt: Ein `Does.Contain` auf den Text der GANZEN Zeile liesse
    /// offen, welche Spalte welches Nachschlagewerk aufloest - und genau das ist der Fehler,
    /// den man hier erwartet (sieben Ids, sechs Listen, dieselbe Struktur).
    [Test]
    public void Loest_alle_Id_Spalten_zu_Namen_auf()
    {
        var cut = MitDialogen<Mitglieder>();
        // Vorbelegt ist der erste Status; dieser Test braucht den ganzen Bestand.
        AlleZeigen(cut);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        foreach (var titel in new[] { "Status", "Register", "Probenreihen", "Anrede", "Geschlecht",
                                      "Jackengröße", "Hosengröße" })
            SpalteEinblenden<MitgliedDto>(cut, titel);

        cut.WaitForState(() => cut.FindAll("tbody td[data-label='Hosengröße']").Count == 3);
        string Zelle(string titel) => cut.Find($"tbody td[data-label='{titel}']").TextContent.Trim();
        Assert.Multiple(() =>
        {
            Assert.That(Zelle("Status"), Is.EqualTo("aktiv"));
            Assert.That(Zelle("Register"), Is.EqualTo("Trommel"));
            Assert.That(Zelle("Probenreihen"), Is.EqualTo("Hauptorchester"));
            Assert.That(Zelle("Anrede"), Is.EqualTo("Frau"));
            Assert.That(Zelle("Geschlecht"), Is.EqualTo("weiblich"));
            Assert.That(Zelle("Jackengröße"), Is.EqualTo("50"));
            Assert.That(Zelle("Hosengröße"), Is.EqualTo("L"));
        });
    }

    /// Eine Id ohne passenden Stammdatenwert darf nicht als leere Zelle verschwinden -
    /// "#7" zeigt, dass dort etwas steht, das nicht aufgeloest werden konnte; eine nicht
    /// gesetzte Id bleibt der Gedankenstrich.
    [Test]
    public void Eine_unbekannte_Id_steht_als_Nummer_eine_fehlende_als_Gedankenstrich()
    {
        handler.Mitglieder = [Mitglied(1, "Ahrens", statusId: 888, registerId: 999, probenreiheId: null)];

        var cut = MitDialogen<Mitglieder>();
        // Status 888 steht in keiner Liste - die Vorbelegung träfe dieses Mitglied nie.
        AlleZeigen(cut);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        SpalteEinblenden<MitgliedDto>(cut, "Status");
        SpalteEinblenden<MitgliedDto>(cut, "Register");
        SpalteEinblenden<MitgliedDto>(cut, "Probenreihen");

        cut.WaitForState(() => cut.FindAll("tbody td[data-label='Probenreihen']").Count == 1);
        Assert.Multiple(() =>
        {
            // Der Mitgliedsstatus ist die einzige der sieben Aufloesungen mit eigener
            // Implementierung (nicht ueber `WertText<T>`) - deshalb gehoert auch sein
            // "#id"-Zweig hierher und nicht nur der von Register und Probenreihe.
            Assert.That(cut.Find("tbody td[data-label='Status']").TextContent.Trim(), Is.EqualTo("#888"));
            Assert.That(cut.Find("tbody td[data-label='Register']").TextContent.Trim(), Is.EqualTo("#999"));
            Assert.That(cut.Find("tbody td[data-label='Probenreihen']").TextContent.Trim(), Is.EqualTo("–"));
        });
    }

    /// Die neun Abfragen der Seite laufen nebenlaeufig - dieser Test sichert, dass wirklich
    /// alle neun hinausgehen und keine der nachgetragenen Listen vergessen wurde. Die neunte
    /// sind die Aemter (seit dem 2026-09-15).
    [Test]
    public void Holt_alle_neun_Listen()
    {
        var cut = MitDialogen<Mitglieder>();
        // Vorbelegt ist der erste Status; dieser Test braucht den ganzen Bestand.
        AlleZeigen(cut);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        Assert.That(handler.Adressen, Is.EquivalentTo(new[]
        {
            "/api/mitglieder",
            "/api/stammdaten/mitgliedsstatus?alle=1",
            "/api/stammdaten/register-stimmlagen?alle=1",
            "/api/stammdaten/anreden?alle=1",
            "/api/stammdaten/geschlecht?alle=1",
            "/api/stammdaten/jackengroessen?alle=1",
            "/api/stammdaten/hosengroessen?alle=1",
            "/api/probenreihen",
            "/api/stammdaten/aemter?alle=1",
        }));
    }

    /// Die vierundzwanzig Spalten sind eine ausdrueckliche Zusage des Briefs ("bei neuen
    /// Listen alle DTO-Felder als Zusatzspalte anbieten") - ohne diesen Test liesse sich
    /// die Haelfte davon streichen, ohne dass irgendetwas rot wuerde. Id und AltId haben
    /// bewusst keine Spalte: die eine ist die Kennung der Zeile, die andere eine
    /// Altsystem-Nummer.
    ///
    /// Seit dem 2026-09-15 heisst "Probenreihe" im Plural, und aus "Ausbilder" ist "Ämter"
    /// geworden - beide zeigen jetzt Listen. Die Zahl der Spalten bleibt dieselbe.
    [Test]
    public void Alle_vierundzwanzig_Spalten_stehen_in_der_Auswahl()
    {
        var cut = MitDialogen<Mitglieder>();
        // Vorbelegt ist der erste Status; dieser Test braucht den ganzen Bestand.
        AlleZeigen(cut);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        cut.Find("button[aria-label='Spalten auswählen']").Click();
        cut.WaitForState(() => cut.FindAll("div.mud-menu-item").Count > 0);

        var eintraege = cut.FindAll("div.mud-menu-item");
        Assert.Multiple(() =>
        {
            Assert.That(eintraege.Select(e => e.TextContent.Trim()), Is.EqualTo(new[]
            {
                "Nachname", "Vorname", "Mitgliedsnummer", "Status", "Register", "Probenreihen",
                "Anrede", "Geschlecht", "E-Mail", "Telefon", "Ort", "PLZ", "Straße",
                "Geburtsdatum", "Eintrittsdatum", "Austrittsdatum", "Ämter", "Spieltermine",
                "Minderjährig", "E-Mail-Benachrichtigung", "Jackengröße", "Hosengröße",
                "Konto", "Angelegt",
            }));
            // Drei sichtbare Spalten, und genau die drei, ueber die die Vorlage auch sucht
            // (searchValue: Nachname, Vorname, Mitgliedsnummer).
            Assert.That(eintraege.Where(e => e.QuerySelector("input[type=checkbox]")!.HasAttribute("checked"))
                    .Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[] { "Nachname", "Vorname", "Mitgliedsnummer" }));
            Assert.That(cut.FindAll("thead th").Select(e => e.TextContent.Trim()),
                Is.EqualTo(new[] { "Nachname", "Vorname", "Mitgliedsnummer" }));
        });
    }

    /// Die gemerkte Reihenfolge ist die GEFILTERTE - wer aus einer eingegrenzten Liste in
    /// ein Mitglied springt, blaettert in genau dieser Liste weiter, nicht in allen.
    ///
    /// Die Richtung hat sich am 2026-09-19 umgedreht: Vorgabe ist jetzt "Alle", eingegrenzt
    /// wird ueber das Statusfeld.
    [Test]
    public void Merkt_sich_die_gefilterte_Reihenfolge_fuer_das_Blaettern()
    {
        var speicher = new ReihenfolgespeicherFake();
        Services.AddSingleton<IReihenfolgespeicher>(speicher);

        var cut = MitDialogen<Mitglieder>();

        cut.WaitForState(() => speicher.Stand.ContainsKey("mitglieder"));
        Assert.That(speicher.Stand["mitglieder"], Is.EqualTo(new[] { 2 }),
            "vorgabeweise der erste Status - den trägt nur Bruns");

        AlleZeigen(cut);

        cut.WaitForState(() => speicher.Stand["mitglieder"].Count == 3);
        Assert.That(speicher.Stand["mitglieder"], Is.EqualTo(new[] { 1, 2, 3 }));
    }

    /// `LeerText` nennt der Brief unter den Nebenfunktionen der Vorlage ausdruecklich
    /// ("Keine Mitglieder in dieser Auswahl."). Zugleich der Weg durch die zweite
    /// Filterregel: Ohne angelegten Stammdatenwert "passiv" bleibt die Auswahl leer, statt
    /// zu raten - hier bis in die Oberflaeche hinein.
    [Test]
    public void Ein_Status_ohne_Mitglieder_zeigt_die_Leermeldung()
    {
        handler.Status = [new(3, 2, "aktiv", 10, true), new(9, 2, "fördernd", 30, true)];

        var cut = MitDialogen<Mitglieder>();
        // Vorbelegt ist der erste Status 3 - Ahrens und Cordes.
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        // "fördernd" trägt niemand.
        StatusWaehlen(cut, 9);

        // Seit Befund B-06 rendert die Tabelle auch dann, wenn der Filter nichts uebrig
        // laesst - die Meldung steht als einzige Zeile IN ihr, nicht an ihrer Stelle.
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1
                               && cut.FindAll("tbody tr")[0].TextContent.Contains("Keine Mitglieder in dieser Auswahl."));
    }

    /// Die Vorlage druckt die Liste (druckTitel="Mitglieder") - ohne `DruckTitel` faellt der
    /// Druckknopf ersatzlos weg, und zwar lautlos.
    [Test]
    public void Die_Liste_laesst_sich_drucken()
    {
        var cut = MitDialogen<Mitglieder>();
        // Vorbelegt ist der erste Status; dieser Test braucht den ganzen Bestand.
        AlleZeigen(cut);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        Assert.That(cut.FindAll("button").Any(b => b.TextContent.Contains("Drucken")), Is.True,
            "Ohne DruckTitel faellt der Druckknopf ersatzlos weg.");
    }

    [Test]
    public void Ein_Zeilenklick_fuehrt_zum_Mitglied_und_der_Knopf_zum_Anlegen()
    {
        var cut = MitDialogen<Mitglieder>();
        // Vorbelegt ist der erste Status; dieser Test braucht den ganzen Bestand.
        AlleZeigen(cut);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);
        Assert.That(cut.FindAll("a").Single(a => a.TextContent.Contains("Neues Mitglied")).GetAttribute("href"),
            Is.EqualTo("/mitglieder/neu"));

        cut.Find("tbody tr").Click();

        var navigation = Services.GetRequiredService<NavigationManager>();
        cut.WaitForState(() => navigation.Uri.Contains("mitglieder/"));
        Assert.That(navigation.Uri, Does.EndWith("/mitglieder/1/bearbeiten"));
    }

    /// Der Ausfall EINER Stammdatenliste darf die Liste nicht umbringen. Vier der acht
    /// Nachschlagewerke speisen ausschliesslich verborgene Spalten - bis hierher verlor der
    /// Benutzer das ganze Mitgliederverzeichnis fuer eine Auskunft, die er gar nicht sehen
    /// wollte. Die betroffene Spalte zeigt jetzt "#82", genau wie bei jeder anderen Id ohne
    /// passenden Wert.
    ///
    /// Die zweite und dritte Zusicherung grenzen den Ausfall ein: Es gibt keine Meldung
    /// (die gehoert dem Ausfall der Mitgliederliste selbst, siehe den Test darunter), und
    /// die uebrigen Nachschlagewerte loesen weiterhin auf.
    [Test]
    public void Der_Ausfall_einer_Stammdatenliste_kostet_nur_ihre_Spalte()
    {
        handler.ScheitertBei = "/stammdaten/anreden";

        var cut = MitDialogen<Mitglieder>();
        // Vorbelegt ist der erste Status; dieser Test braucht den ganzen Bestand.
        AlleZeigen(cut);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);
        SpalteEinblenden<MitgliedDto>(cut, "Anrede");
        SpalteEinblenden<MitgliedDto>(cut, "Register");

        cut.WaitForState(() => cut.FindAll("tbody td[data-label='Register']").Count == 3);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("tbody td[data-label='Anrede']").TextContent.Trim(), Is.EqualTo("#82"));
            Assert.That(cut.Markup, Does.Not.Contain("Die Daten konnten nicht geladen werden."));
            Assert.That(cut.Find("tbody td[data-label='Register']").TextContent.Trim(), Is.EqualTo("Trommel"));
            Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("Ahrens"));
        });
    }

    /// Und der Gegenbeweis: Faellt die Mitgliederliste SELBST aus, steht die Meldung
    /// weiterhin da. Ohne sie zeigte die Seite eine leere Tabelle und behauptete damit, es
    /// gebe keine Mitglieder.
    [Test]
    public void Der_Ausfall_der_Mitgliederliste_selbst_wird_weiterhin_gemeldet()
    {
        handler.ScheitertBei = "/api/mitglieder";

        var cut = MitDialogen<Mitglieder>();

        cut.WaitForState(() => cut.Markup.Contains("Die Daten konnten nicht geladen werden."));
        Assert.Pass();
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = MitDialogen<Mitglieder>();

        cut.WaitForState(() => cut.Markup.Contains("Die Daten konnten nicht geladen werden."));
        Assert.Pass();
    }

    // --- Der Mitgliedsstatus als Lookup (Nutzer am 2026-09-19) ---
    //
    // "Die Selektion nach Mitgliedsstatus muss in einem Lookup auswählbar sein - da die
    // Tabelle Mitgliedsstatus ja wachsen kann." Ein fester Schalter je Wert ginge nur,
    // solange es zwei sind.

    /// Das Feld bietet JEDEN aktiven Status an - auch einen, den es beim Bau der Seite noch
    /// nicht gab. Genau das war der Anlass.
    [Test]
    public void Das_Statusfeld_bietet_auch_neue_Werte_an()
    {
        handler.Status = [new(3, 2, "aktiv", 10, true), new(7, 2, "passiv", 20, true),
                          new(42, 2, "Ehrenmitglied", 30, true)];

        var cut = MitDialogen<Mitglieder>();

        cut.WaitForState(() => cut.FindComponents<Auswahlfeld>().Any(f => f.Instance.Name == "mitgliedsstatus"));
        var eintraege = cut.FindComponents<Auswahlfeld>()
            .Single(f => f.Instance.Name == "mitgliedsstatus").Instance.Eintraege
            .Select(e => e.Text).ToList();

        Assert.That(eintraege.Any(e => e.StartsWith("Ehrenmitglied")), Is.True,
            "ein neu angelegter Status muss ohne Codeänderung wählbar sein");
        Assert.That(eintraege, Has.Count.EqualTo(4), "die drei Status plus \"Alle\"");
        Assert.That(eintraege[0], Does.StartWith("Alle"), "\"Alle\" steht oben und ist die Vorauswahl");
    }

    /// Die Zahl im Text ersetzt das Durchprobieren - wie an den Schaltern daneben.
    [Test]
    public void Das_Statusfeld_nennt_die_Gruppengroesse()
    {
        handler.Status = [new(3, 2, "aktiv", 10, true), new(7, 2, "passiv", 20, true)];

        var cut = MitDialogen<Mitglieder>();

        cut.WaitForState(() => cut.FindComponents<Auswahlfeld>().Any(f => f.Instance.Name == "mitgliedsstatus"));
        var eintraege = cut.FindComponents<Auswahlfeld>()
            .Single(f => f.Instance.Name == "mitgliedsstatus").Instance.Eintraege
            .Select(e => e.Text).ToList();

        // Zwei Mitglieder tragen Status 3 (Ahrens, Cordes), eines Status 7 (Bruns).
        Assert.That(eintraege, Does.Contain("aktiv (2)"));
        Assert.That(eintraege, Does.Contain("passiv (1)"));
    }

    // --- Die Ämterverteilung zum Ausdrucken (Nutzer am 2026-09-19) ---
    //
    // Geprüft werden die ZEILEN, die in den Druck gehen - nicht das erzeugte PDF. Was das
    // PDF daraus macht, ist Sache des Endpunkts und dort geprüft.

    private List<List<string>> Aemterzeilen(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut)
    {
        var knopf = cut.FindComponents<DruckKnopf>().Single(k => k.Instance.Titel == "Ämterverteilung");
        return knopf.Instance.Zeilen();
    }

    [Test]
    public void Die_Aemterverteilung_nennt_je_Amt_wer_es_innehat()
    {
        handler.Mitglieder =
        [
            Mitglied(1, "Ahrens", amtId: 61),
            Mitglied(2, "Bruns", amtId: 61),
            Mitglied(3, "Cordes", amtId: 62),
        ];

        var cut = MitDialogen<Mitglieder>();
        cut.WaitForState(() => cut.FindComponents<DruckKnopf>().Any(k => k.Instance.Titel == "Ämterverteilung"));

        var zeilen = Aemterzeilen(cut);
        Assert.Multiple(() =>
        {
            Assert.That(zeilen.Where(z => z[0] == "Kassenwart").Select(z => z[1]),
                Is.EqualTo(new[] { "Lina Ahrens", "Lina Bruns" }), "nach Nachname sortiert");
            Assert.That(zeilen.Where(z => z[0] == "Ausbilder").Select(z => z[1]),
                Is.EqualTo(new[] { "Lina Cordes" }));
        });
    }

    /// Der eigentliche Zweck einer Verteilungsübersicht: zu sehen, was NICHT besetzt ist.
    [Test]
    public void Ein_unbesetztes_Amt_steht_mit_drin()
    {
        handler.Mitglieder = [Mitglied(1, "Ahrens", amtId: 61)];

        var cut = MitDialogen<Mitglieder>();
        cut.WaitForState(() => cut.FindComponents<DruckKnopf>().Any(k => k.Instance.Titel == "Ämterverteilung"));

        var zeilen = Aemterzeilen(cut);
        var ausbilder = zeilen.Single(z => z[0] == "Ausbilder");
        Assert.That(ausbilder[1], Does.Contain("nicht besetzt"));
    }

    /// **Über den ganzen Bestand, nicht über die gefilterte Liste.** Vorgabeweise steht die
    /// Liste auf "Aktive Spieler"; ein ausgetretenes Mitglied mit Amt fehlt dort - in der
    /// Ämterübersicht darf es nicht fehlen, sonst ist sie still unvollständig.
    [Test]
    public void Die_Aemterverteilung_uebergeht_den_Filter_der_Liste()
    {
        handler.Mitglieder =
        [
            Mitglied(1, "Ahrens", amtId: 61),
            Mitglied(2, "Bruns", statusId: 7, amtId: 62),
        ];

        handler.Status = [new(3, 2, "aktiv", 10, true), new(7, 2, "passiv", 20, true)];

        var cut = MitDialogen<Mitglieder>();
        cut.WaitForState(() => cut.FindComponents<DruckKnopf>().Any(k => k.Instance.Titel == "Ämterverteilung"));

        // Die Liste auf einen Status eingrenzen - Bruns trägt 3 wie Ahrens nicht, sondern 7
        // nur, wenn es so gesetzt ist. Hier grenzt Status 3 auf Ahrens ein.
        StatusWaehlen(cut, 3);

        // In der eingegrenzten Liste ist das zweite Mitglied nicht zu sehen …
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        // … im Ausdruck der Ämter schon.
        var zeilen = Aemterzeilen(cut);
        Assert.That(zeilen.Single(z => z[0] == "Ausbilder")[1], Is.EqualTo("Lina Bruns"));
    }
}
