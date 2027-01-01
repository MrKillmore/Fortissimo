using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Kunden;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Rechnungen;
using Fortissimo.Shared.Spielauftraege;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Shared.Termine;
using Fortissimo.Shared.Zusagen;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;
using TerminZeile = Fortissimo.Shared.Termine.MindestbesetzungZeileDto;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TerminBearbeitenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public TerminDto Termin { get; set; } = Fixture();
        public List<TerminartDto> Terminarten { get; set; } =
            [new(3, "Probe", 0, true, null, true, null, []), new(8, "Straßenumzug", 0, true, null, true, null, [])];
        public List<KundeDto> Kunden { get; set; } = [Kunde(2, "Ortsamt"), Kunde(4, "Schützenverein")];
        public List<InstrumententypDto> Typen { get; set; } =
            [new(5, "Flöte", 0, true, []), new(9, "Trommel", 0, true, [])];
        public List<ZusageDto> Zusagen { get; set; } =
        [
            new(101, 7, 31, "u-1", ZusageStatus.ZUGESAGT),
            new(102, 7, 32, "u-2", ZusageStatus.OFFEN),
        ];
        public List<MitgliedDto> Mitglieder { get; set; } =
        [
            // 31 und 32 haben Zusagen (siehe `Zusagen`), 33 nicht - nur er steht im
            // Anfragefeld des Zusagen-Reiters.
            Mitglied(31, "Anna", "Ahrens"),
            Mitglied(32, "Bernd", "Baum"),
            Mitglied(33, "Zora", "Zimmer"),
        ];
        public List<int> Anwesende { get; set; } = [];
        public TerminBesetzungDto Besetzung { get; set; } = new(41, "Marsch",
            [new BesetzungZeileDto(5, "Flöte", 1, Zugesagt: 1, Abgesagt: 0, NichtBeantwortet: 2, Anwesend: 3, Mindestanzahl: 4)]);
        public List<DateianhangDto> Dateien { get; set; } = [];

        /// Gesetzt heisst: Terminarten, Kunden und Instrumententypen fallen aus - das
        /// Formular hat dann in drei Klapplisten nichts anzubieten. Alle drei antworten mit
        /// derselben Meldung, damit die Zusicherung nicht davon abhaengt, welche der drei
        /// nebenlaeufigen Abfragen `Task.WhenAll` zuerst durchreicht.
        public bool NachschlagewerkeFehlen { get; set; }

        public int Kopieraufrufe { get; private set; }

        public string? PatchRumpf { get; private set; }
        public List<string> Pfade { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.PathAndQuery;
            Pfade.Add($"{anfrage.Method} {pfad}");

            if (anfrage.Method == HttpMethod.Patch && pfad.Contains("/termine/"))
            {
                PatchRumpf = await anfrage.Content!.ReadAsStringAsync(ct);
                return Json(Termin);
            }
            // Der Besetzungsblock des Stammdaten-Reiters. Eigener Zweig VOR allen anderen,
            // damit kein Sammelzweig ihn mit einer fremden Antwort bedient.
            if (pfad.EndsWith("/besetzung", StringComparison.Ordinal)) return Json(Besetzung);
            // Der Zweig fuer die Zusagen steht VOR dem fuer den Termin: "/termine/7/zusagen"
            // endet nicht auf "/termine/7", aber ein Sammelzweig mit Contains traefe beides.
            // Und der POST-Zweig steht vor dem GET-Zweig: Beide Pfade sind derselbe, nur die
            // Methode unterscheidet sie. Die angelegte Zusage laesst die Liste WACHSEN -
            // sonst koennte kein Test sehen, ob der Reiterzaehler nachzieht.
            // Der Kopier-Endpunkt. VOR dem Zweig fuer "/termine/7": Beide Pfade beginnen
            // gleich, und der neue Termin ist ein ANDERER Datensatz - gaebe der Handler hier
            // die Quelle zurueck, bliebe gruen, was gar nichts kopiert.
            if (anfrage.Method == HttpMethod.Post && pfad.EndsWith("/kopie"))
            {
                Kopieraufrufe++;
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = JsonInhalt(Termin with
                    {
                        Id = 88,
                        Datum = new DateTime(2027, 4, 4, 0, 0, 0, DateTimeKind.Utc),
                        Status = TerminStatus.ANGEFRAGT,
                    }),
                };
            }
            if (anfrage.Method == HttpMethod.Post && pfad.EndsWith("/zusagen"))
            {
                Zusagen = [.. Zusagen, new ZusageDto(105, 7, 33, "u-5", ZusageStatus.OFFEN)];
                return new HttpResponseMessage(HttpStatusCode.Created) { Content = JsonInhalt(Zusagen[^1]) };
            }
            if (pfad.EndsWith("/zusagen")) return Json(Zusagen);
            if (pfad.EndsWith("/anwesenheit")) return Json(Anwesende);
            if (pfad.EndsWith("/mitglieder")) return Json(Mitglieder);
            if (pfad.Contains("/dateianhaenge")) return Json(Dateien);
            if (pfad.EndsWith("/termine/7")) return Json(Termin);
            if (pfad.EndsWith("/terminarten")) return NachschlagewerkeFehlen ? Kaputt() : Json(Terminarten);
            if (pfad.EndsWith("/kunden")) return NachschlagewerkeFehlen ? Kaputt() : Json(Kunden);
            if (pfad.EndsWith("/instrumententypen")) return NachschlagewerkeFehlen ? Kaputt() : Json(Typen);
            if (pfad.Contains("/stammdaten/")) return Json(new List<Fortissimo.Shared.Stammdaten.StammdatenWertDto>());
            // Der Abrechnungsreiter holt beide Vorgangslisten, sobald er geoeffnet wird -
            // leer, weil diese Klasse nur prueft, WELCHE Bloecke der Reiter traegt. Was die
            // Bloecke selbst tun, steht in TerminAbrechnungTests.
            if (pfad.EndsWith("/rechnungen")) return Json(new List<RechnungMitTerminDto>());
            if (pfad.EndsWith("/spielauftraege")) return Json(new List<SpielauftragMitTerminDto>());

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Json<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonInhalt(inhalt) };

        private static HttpContent JsonInhalt<T>(T inhalt) =>
            JsonContent.Create(inhalt, options: JsonVertrag.Optionen);

        private static HttpResponseMessage Kaputt() =>
            new(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent(
                    """{"statusCode":500,"message":"Auswahllisten nicht erreichbar","error":"Internal Server Error"}"""),
            };
    }

    /// Wortgleich zum Helfer in `TerminZusagenTests` - zwei gleiche Fixture-Helfer in zwei
    /// Testklassen sind hier ausdruecklich in Ordnung, die bestehenden Seitentests halten es
    /// genauso (AusruestungTests, BenutzerTests, ErziehungsberechtigteTests).
    private static MitgliedDto Mitglied(int id, string vorname, string nachname) =>
        new(id, null, null, vorname, nachname, null, null, null, null, null, null, null,
            2, null, null, null, null, DateTime.UnixEpoch, true, true, null, null, null, false, [], []);

    private static KundeDto Kunde(int id, string name, string? ort = null, string? uhrzeit = null,
        int? dauer = null) =>
        new(id, null, name, KundeStatus.KUNDE, null, null, null, null, null, null,
            ort, uhrzeit, null, null, null, dauer, null, DateTime.UnixEpoch);

    /// **Die Fixture-Regel**: Kein Feld traegt den Wert, den ein leeres Formular ohnehin
    /// haette. Terminart 8 ist die ZWEITE von zwei, Kunde 4 der zweite von zwei,
    /// Instrumententyp 9 der zweite von zwei; der Status ist BESTAETIGT und damit nicht der
    /// erste der Aufzaehlung; `OeffentlichSichtbar` ist true, nicht false; jedes Textfeld
    /// traegt Text, jede Zahl ist ungleich null. Ohne das waere die Probe "Vorbelegung
    /// abschalten -> Test rot" wertlos.
    private static TerminDto Fixture() => new(
        Id: 7, AltId: null, Bezeichnung: "Osterumzug",
        Datum: new DateTime(2026, 4, 5, 0, 0, 0, DateTimeKind.Utc),
        TerminartId: 8, KundeId: 4, PreisCent: 50000,
        Status: TerminStatus.BESTAETIGT, OeffentlichSichtbar: true,
        Auftrittsort: "Marktplatz", AuftrittsortUhrzeit: "19:00",
        Treffpunkt: "Vereinsheim", TreffpunktUhrzeit: "18:00",
        DauerGesamtMinuten: 180, DauerAuftrittMinuten: 90,
        Ablaufplan: "Antreten, Marsch, Standkonzert",
        ZusageAblaufdatum: new DateTime(2026, 3, 20, 0, 0, 0, DateTimeKind.Utc),
        ErinnerungVorTerminGesendetAm: null,
        CreatedAt: new DateTime(2026, 1, 2, 8, 30, 0, DateTimeKind.Utc),
        Mindestbesetzung: [new TerminZeile(55, 7, 9, 2, 3)]);

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(ApiHandler handler)
    {
        Services.AddSingleton(ApiMit(handler));
        return Render(builder =>
        {
            builder.OpenComponent<MudBlazor.MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudBlazor.MudDialogProvider>(1);
            builder.CloseComponent();
            builder.OpenComponent<TerminBearbeiten>(2);
            builder.AddComponentParameter(3, nameof(TerminBearbeiten.Id), 7);
            builder.CloseComponent();
        });
    }

    /// Wartet, bis der Termin steht und das Stammdaten-Panel mit seinen vorbelegten Feldern
    /// gerendert ist. Mehr braucht kein Test, der nur tippt und speichert: Die Vorbelegung
    /// geschieht in `OnParametersSet`, also im selben Durchgang wie das erste Rendern des
    /// Formulars - die drei Nachschlagelisten kommen spaeter und setzen kein Feld zurueck.
    private static void WarteAufDasFormular(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut)
    {
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        cut.WaitForState(() => cut.FindAll("input[name='bezeichnung']").Count > 0);
    }

    /// Zusaetzlich: die drei Nachschlagelisten sind da. **Vor jedem `.Input(...)` in ein
    /// Auswahlfeld noetig** - traefe die Eingabe eine `SearchFunc`, die noch nichts zu
    /// finden hat, suchte MudAutocomplete nicht von selbst noch einmal, und der Test liefe
    /// in seine Zeitgrenze. "Trommel" steht erst in der Besetzungszeile, wenn die
    /// Instrumententypen geladen sind (vorher "#9"), und alle drei Listen werden gemeinsam
    /// nach einem `Task.WhenAll` gesetzt.
    ///
    /// Nur dort, wo es gebraucht wird: Als Wartepunkt fuer ALLE Tests haette diese Zeile die
    /// Probe auf die Fixture-Regel entwertet - ohne Vorbelegung gibt es keine
    /// Besetzungszeile, jeder Test waere dann an der Zeitgrenze gescheitert statt an seiner
    /// Zusicherung, und der Bericht haette "elf rot" gemeldet, ohne dass eine einzige
    /// Zusicherung etwas bewiesen haette.
    private static void WarteAufDieNachschlagewerke(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut)
    {
        WarteAufDasFormular(cut);
        cut.WaitForState(() => cut.Markup.Contains("Trommel"));
    }

    /// Der Besetzungsblock steht im Stammdaten-Reiter DIREKT UNTER dem Formular - dort wird
    /// die Mindestbesetzung eingegeben, Soll und Ist sollen beieinanderstehen. Geprueft wird
    /// die REIHENFOLGE im Markup, nicht blosse Anwesenheit: Ein Block im falschen Reiter
    /// oder ueber dem Formular bestuende eine reine Anwesenheitspruefung mit.
    [Test]
    public void Der_Besetzungsblock_steht_unter_dem_Terminformular()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll(".fs-besetzung [data-zeile]").Count == 1);

        var markup = cut.Markup;
        Assert.Multiple(() =>
        {
            Assert.That(markup.IndexOf("fs-termin", StringComparison.Ordinal), Is.GreaterThan(-1));
            Assert.That(markup.IndexOf("fs-besetzung", StringComparison.Ordinal),
                Is.GreaterThan(markup.IndexOf("fs-termin", StringComparison.Ordinal)),
                "der Besetzungsblock gehoert UNTER das Formular");
            // Die Zahlen des Blocks kommen vom eigenen Endpunkt, nicht aus dem Termin-DTO.
            Assert.That(handler.Pfade, Has.Some.EqualTo("GET /api/termine/7/besetzung"));
            Assert.That(cut.Find(".fs-besetzung [data-zeile='5-1']").ClassList, Does.Contain("fs-unterbesetzt"),
                "1 von 4 ist unterbesetzt");
        });
    }

    [Test]
    public void Zeigt_Titel_Kopfzeile_und_beide_Marken()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(cut.Find("h1").TextContent, Does.Contain("Osterumzug"));

        // **An den UNTERTITEL binden, nicht an cut.Markup** (Befund S1-7 der
        // Vorabpruefung): Der Stammdaten-Reiter ist beim Oeffnen aktiv, und seine
        // Eingabefelder tragen "05.04.2026", "Marktplatz", "Schützenverein" und
        // "Bestätigt" ohnehin als value-Attribut. Eine Zusicherung auf das Seitenmarkup
        // bliebe gruen, auch wenn `Kopfzeile` den Kunden oder das Datum ganz weglaesst.
        // `Seitenkopf` rendert den Untertitel als eigenen Knoten direkt unter dem <h1>.
        cut.WaitForState(() => cut.Find("header p.mud-typography-body2").TextContent.Contains("Schützenverein"));
        var untertitel = cut.Find("header p.mud-typography-body2").TextContent.Trim();
        Assert.That(untertitel, Is.EqualTo("05.04.2026 · 19:00 Uhr · Marktplatz · Schützenverein"));

        // Zwei Marken: Status und Zusagestand.
        Assert.That(cut.Markup, Does.Contain("Bestätigt"));
        Assert.That(cut.Markup, Does.Contain("1 von 2 zugesagt"));
    }

    /// Der Rueckweg in die Liste - aus JEDEM Reiter erreichbar. Ohne ihn gaebe es aus den
    /// Unterreitern keinen Weg zurueck ausser der Seitenleiste (Befund S2-1 der
    /// Vorabpruefung). Ein echter Verweis, kein Knopf mit Klickbehandlung: nur der ist per
    /// Tabulator erreichbar und laesst sich im Kontextmenue oeffnen (Lehre 4 aus Plan 3).
    [Test]
    public void Aus_jedem_Reiter_fuehrt_ein_Verweis_zurueck_in_die_Liste()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(cut.Find("a.fs-zur-liste").GetAttribute("href"), Is.EqualTo("/termine"));

        // Auch nach einem Reiterwechsel - der Knopf haengt am Seitenkopf, nicht am Panel.
        cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Dateien")).Click();
        cut.WaitForState(() => cut.Markup.Contains("Noch keine Dateien vorhanden"));

        Assert.That(cut.Find("a.fs-zur-liste").GetAttribute("href"), Is.EqualTo("/termine"));
    }

    [TestCase("%2Fstatistik%2Fzuverlaessigkeit%2F14%3Fart%3DFehlt", "/statistik/zuverlaessigkeit/14?art=Fehlt")]
    [TestCase("https%3A%2F%2Fexample.org", "/termine")]
    [TestCase("%2F%2Fexample.org", "/termine")]
    public void Zurueck_fuehrt_nur_in_die_Statistik_oder_in_die_Liste(string rueckweg, string erwartet)
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>()
            .NavigateTo($"/termine/7/bearbeiten?zurueck={rueckweg}");

        cut.WaitForAssertion(() => Assert.That(cut.Find("a.fs-zur-liste").GetAttribute("href"), Is.EqualTo(erwartet)));
    }

    /// Die Seite zeigt den AUFGERUFENEN Termin. In 4c sicherten drei von fuenf Reitern das
    /// nicht zu - eine fest verdrahtete Id blieb dort gruen, und ein Anwesenheitshaken waere
    /// an die falsche Person gegangen. SABOTAGE: `Api.Termin(Id)` -> `Api.Termin(1)`, dieser
    /// Test muss rot werden.
    [Test]
    public void Fragt_genau_den_aufgerufenen_Termin_ab()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(handler.Pfade, Does.Contain("GET /api/termine/7"));
        Assert.That(handler.Pfade.Any(p => p.Contains("/termine/1")), Is.False);
    }

    /// Muster C: Die `Reiterleiste` rendert nur das aktive Blatt. Die
    /// Dateiliste fragt ihre Anhaenge also erst beim Oeffnen ihres Reiters ab - die ZAEHLER
    /// dagegen laedt die Seite sofort (siehe "Entschiedene Punkte", Punkt 2).
    ///
    /// **Der Name sagt genau, was geprueft wird** (Befund S1-11): Weil der Zaehler
    /// `dateianhaenge` beim Oeffnen der Seite ohnehin holt, ist `vorher` bereits 1 -
    /// zugesichert wird also "der Klick loest eine WEITERE Abfrage aus", nicht "vorher kam
    /// keine". Zaehne hat der Test trotzdem (rendert die Leiste alle Blaetter, wird er
    /// rot); die
    /// eigentliche Faulheit sieht erst die Handpruefung im Netzwerkmitschnitt.
    [Test]
    public void Der_Klick_auf_den_Dateireiter_loest_eine_weitere_Abfrage_aus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        var vorher = handler.Pfade.Count(p => p.Contains("/dateianhaenge?"));

        cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Dateien")).Click();
        cut.WaitForState(() => cut.Markup.Contains("Noch keine Dateien vorhanden"));

        Assert.That(handler.Pfade.Count(p => p.Contains("/dateianhaenge?")), Is.GreaterThan(vorher));

        // **Und JEDE dieser Abfragen nennt den aufgerufenen Termin** (Befund B2). Zwei
        // verschiedene Stellen fragen: der Zaehler der Seite (`TerminBearbeiten`, deshalb ist
        // `vorher` bereits 1) und die Dateiliste im Reiter. `Is.All` trifft beide - ein
        // `Does.Contain` traefe nur eine, weil die jeweils andere den richtigen Pfad
        // weiterhin schickte. SABOTAGE PFLICHT, beide einzeln: `EntityId` bzw. `Id` durch
        // `1` ersetzen -> dieser Test wird jedes Mal rot.
        Assert.That(vorher, Is.EqualTo(1), "der Zaehler der Seite fragt schon beim Oeffnen");
        Assert.That(handler.Pfade.Where(p => p.Contains("/dateianhaenge")),
            Is.All.EqualTo("GET /api/dateianhaenge?entityType=Termin&entityId=7"));
    }

    /// Der Zaehler am Reiter - die Auskunft, fuer die die Seite die Zahlen sofort holt.
    [Test]
    public void Die_Reiter_tragen_ihre_Zaehler()
    {
        var handler = new ApiHandler();
        handler.Dateien = [new(1, "Ablauf.pdf", "application/pdf", 1024, "k1", 2, null, DateTime.UnixEpoch,
            [new VerknuepfungZeileDto(11, "Termin", 7)])];
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.WaitForState(() => cut.Markup.Contains("Dateien (1)"));
        Assert.That(cut.Markup, Does.Contain("Dateien (1)"));
        // Der Zusagenzaehler kommt aus derselben sofort geholten Liste wie die Kopfmarke.
        Assert.That(cut.Markup, Does.Contain("Zusagen (2)"));
    }

    /// **Nur das geaenderte Feld geht hinaus.** Die Fixture setzt jedes Feld auf einen Wert,
    /// den ein leeres Formular nicht haette - `Does.Not.Contain` ist damit aussagekraeftig.
    /// ASCII: `Does.Contain` auf einen Umlaut im Rumpf traefe nie (JsonVertrag escapt ihn).
    [Test]
    public void Nur_das_geaenderte_Feld_geht_ins_PATCH()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        WarteAufDasFormular(cut);

        cut.Find("input[name='bezeichnung']").Change("Osterumzug 2026");
        cut.Find("form.fs-termin button[type='submit']").Click();
        cut.WaitForState(() => handler.PatchRumpf is not null);

        Assert.That(handler.PatchRumpf, Does.Contain("\"bezeichnung\":\"Osterumzug 2026\""));
        Assert.That(handler.PatchRumpf, Does.Not.Contain("terminartId"));
        Assert.That(handler.PatchRumpf, Does.Not.Contain("kundeId"));
        Assert.That(handler.PatchRumpf, Does.Not.Contain("preisCent"));
        Assert.That(handler.PatchRumpf, Does.Not.Contain("status"));
        Assert.That(handler.PatchRumpf, Does.Not.Contain("oeffentlichSichtbar"));
        Assert.That(handler.PatchRumpf, Does.Not.Contain("mindestbesetzung"));
        Assert.That(handler.PatchRumpf, Does.Not.Contain("dauerGesamtMinuten"));
    }

    /// **Jedes der sechzehn Felder einmal POSITIV zugesichert** (Befund B1 der Modulpruefung
    /// der Terminseite). Bis dahin waren nur vier gedeckt: Ersetzte man die zwoelf uebrigen
    /// `Feld<…>.Mit(…)`-Zweige in `Aenderungen` durch `Feld<…>.Leer` - "dieses Feld geht nie
    /// hinaus" -, blieben alle 590 Tests gruen. Das ist die gefaehrlichere Richtung als "geht
    /// immer hinaus", die `Nur_das_geaenderte_Feld_geht_ins_PATCH` oben abfaengt: Der
    /// Benutzer bekaeme "Termin gespeichert.", wuerde in die Liste geschickt, und die
    /// Aenderung waere fort - er merkte es erst beim naechsten Oeffnen.
    ///
    /// **`Is.EqualTo` auf den GANZEN Rumpf**, nicht `Does.Contain`: Damit ist jede Zeile
    /// zugleich ihre eigene Abwesenheitszusicherung - kein zweites Feld schleicht sich mit
    /// hinaus, und die Reihenfolge im Rumpf ist die Eigenschaftsreihenfolge von
    /// `UpdateTerminDto`, also fest. Die Fixture-Regel traegt das Ganze: Jede Eingabe unten
    /// weicht von dem ab, was die Fixture gesetzt hat.
    ///
    /// Elf der sechzehn Felder stehen hier - die drei Klapplisten brauchen einen anderen
    /// Handgriff (`Ein_gewaehlter_Klapplistenwert_geht_allein_hinaus`), das Kaestchen
    /// ebenfalls (`Ein_umgeschaltetes_Kaestchen_geht_allein_hinaus`), und die
    /// Mindestbesetzung hat ihre beiden eigenen Tests darunter.
    ///
    /// SABOTAGE PFLICHT, je Zeile einzeln: den zugehoerigen Zweig in
    /// `TerminFormular.Aenderungen` auf `Feld<…>.Leer` festnageln -> genau dieser Fall rot.
    [TestCase("input[name='bezeichnung']", "Osterumzug 2026", """{"bezeichnung":"Osterumzug 2026"}""")]
    [TestCase("input[name='datum']", "12.04.2026", """{"datum":"2026-04-12T00:00:00Z"}""")]
    [TestCase("input[name='preis']", "250,00", """{"preisCent":25000}""")]
    [TestCase("input[name='auftrittsort']", "Festwiese", """{"auftrittsort":"Festwiese"}""")]
    [TestCase("input[name='auftrittsort-uhrzeit']", "20:15", """{"auftrittsortUhrzeit":"20:15"}""")]
    [TestCase("input[name='treffpunkt']", "Kirchplatz", """{"treffpunkt":"Kirchplatz"}""")]
    [TestCase("input[name='treffpunkt-uhrzeit']", "17:45", """{"treffpunktUhrzeit":"17:45"}""")]
    [TestCase("input[name='dauer-gesamt']", "200", """{"dauerGesamtMinuten":200}""")]
    [TestCase("input[name='dauer-auftritt']", "120", """{"dauerAuftrittMinuten":120}""")]
    [TestCase("textarea[name='ablaufplan']", "Antreten, Standkonzert", """{"ablaufplan":"Antreten, Standkonzert"}""")]
    [TestCase("input[name='zusage-ablauf']", "25.03.2026", """{"zusageAblaufdatum":"2026-03-25T00:00:00Z"}""")]
    public void Ein_geaendertes_Feld_geht_allein_hinaus(string waehler, string eingabe, string erwartet)
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        WarteAufDasFormular(cut);

        cut.Find(waehler).Change(eingabe);
        cut.Find("form.fs-termin button[type='submit']").Click();
        cut.WaitForState(() => handler.PatchRumpf is not null);

        Assert.That(handler.PatchRumpf, Is.EqualTo(erwartet));
        // Und er geht an den AUFGERUFENEN Termin (Befund B2): `Api.TerminAendern(Termin.Id, …)`
        // -> `1` blieb bis zur Modulpruefung unbemerkt, weil nur der Rumpf geprueft wurde.
        Assert.That(handler.Pfade, Does.Contain("PATCH /api/termine/7"));
    }

    /// Die Gegenrichtung: **ein geleertes Feld geht als `null` hinaus**, nicht als fehlendes
    /// Feld - sonst liesse sich ein einmal eingetragener Auftrittsort nie wieder loeschen.
    /// Auch hier der ganze Rumpf, also zugleich die Zusicherung, dass sonst nichts mitgeht.
    ///
    /// Bezeichnung und Datum fehlen in dieser Liste mit Absicht: Sie stehen in
    /// `Pflichtfelder`, ein leeres Feld sperrt dort den Speichern-Knopf
    /// (`Ein_geleerter_Titel_sperrt_das_Speichern`). Das Zusage-Ablaufdatum steht dagegen
    /// ausdruecklich hier - sein Leeren ist eine fachlich gewollte Handlung (ein Termin ohne
    /// eigene Frist faellt auf das Termindatum zurueck, siehe UpdateTerminDto).
    [TestCase("input[name='preis']", """{"preisCent":null}""")]
    [TestCase("input[name='auftrittsort']", """{"auftrittsort":null}""")]
    [TestCase("input[name='auftrittsort-uhrzeit']", """{"auftrittsortUhrzeit":null}""")]
    [TestCase("input[name='treffpunkt']", """{"treffpunkt":null}""")]
    [TestCase("input[name='treffpunkt-uhrzeit']", """{"treffpunktUhrzeit":null}""")]
    [TestCase("input[name='dauer-gesamt']", """{"dauerGesamtMinuten":null}""")]
    [TestCase("input[name='dauer-auftritt']", """{"dauerAuftrittMinuten":null}""")]
    [TestCase("textarea[name='ablaufplan']", """{"ablaufplan":null}""")]
    [TestCase("input[name='zusage-ablauf']", """{"zusageAblaufdatum":null}""")]
    public void Ein_geleertes_Feld_geht_als_null_hinaus(string waehler, string erwartet)
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        WarteAufDasFormular(cut);

        cut.Find(waehler).Change("");
        cut.Find("form.fs-termin button[type='submit']").Click();
        cut.WaitForState(() => handler.PatchRumpf is not null);

        Assert.That(handler.PatchRumpf, Is.EqualTo(erwartet));
    }

    /// Die drei Klapplisten - derselbe Nachweis, nur ueber MudAutocomplete statt ueber ein
    /// `Change`. Die gewaehlten Werte sind jeweils NICHT die der Fixture: Terminart 3 statt 8,
    /// Kunde 2 statt 4, Status STORNIERT statt BESTAETIGT.
    ///
    /// Der Kundenwechsel belegt hier ausdruecklich nichts vor - die Fixture hat jedes Feld
    /// gefuellt, und `KundeGewaehlt` fasst nur leere an. Genau deshalb steht im erwarteten
    /// Rumpf nur `kundeId`; ginge mehr hinaus, waere die Vorbelegungsregel verletzt.
    [TestCase("terminart", "Probe", """{"terminartId":3}""")]
    [TestCase("kunde", "Ortsamt", """{"kundeId":2}""")]
    [TestCase("status", "Storniert", """{"status":"STORNIERT"}""")]
    public void Ein_gewaehlter_Klapplistenwert_geht_allein_hinaus(string feld, string suche, string erwartet)
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        WarteAufDieNachschlagewerke(cut);

        cut.Find($"input[name='{feld}']").Input(suche);
        KlickeErstenEintrag(cut);

        cut.Find("form.fs-termin button[type='submit']").Click();
        cut.WaitForState(() => handler.PatchRumpf is not null);

        Assert.That(handler.PatchRumpf, Is.EqualTo(erwartet));
    }

    /// Das sechzehnte Feld: das Kaestchen "Öffentlich sichtbar". Die Fixture setzt es auf
    /// `true` - abgeschaltet wird es hier, sonst waere "umgeschaltet" von "nie angefasst"
    /// nicht zu unterscheiden.
    [Test]
    public void Ein_umgeschaltetes_Kaestchen_geht_allein_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        WarteAufDasFormular(cut);

        var kaestchen = cut.Find("input[name='oeffentlich']");
        Assert.That(kaestchen.HasAttribute("checked"), Is.True, "die Fixture startet sichtbar");

        kaestchen.Change(false);
        cut.Find("form.fs-termin button[type='submit']").Click();
        cut.WaitForState(() => handler.PatchRumpf is not null);

        Assert.That(handler.PatchRumpf, Is.EqualTo("""{"oeffentlichSichtbar":false}"""));
    }

    /// **Regel 5, die kritische Stelle dieses Teilplans.** Die Mindestbesetzung geht als
    /// SCHREIBform hinaus - ohne `id` und ohne `terminId`. Mit der Leseform antwortete der
    /// Server mit 400 (forbidNonWhitelisted), und genau dort hatte das Projekt schon einmal
    /// einen kritischen Fehler.
    ///
    /// **Die Liste muss dafuer NICHT-LEER hinausgehen** (Befund S1-4 der Vorabpruefung):
    /// Ein `{"mindestbesetzung":[]}` kann kein `id` und kein `terminId` enthalten, die
    /// beiden `Does.Not.Contain` waeren dann trivial wahr - gleichgueltig, was
    /// `Mindestbesetzung.Aus` tut. Deshalb wird hier eine ZWEITE Zeile angelegt und die
    /// vorhandene behalten; die erste Zeile stammt aus der Fixture und ist damit durch
    /// `Mindestbesetzung.Aus` gelaufen, die zweite nicht.
    [Test]
    public void Die_Mindestbesetzung_geht_ohne_Id_und_TerminId_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        WarteAufDieNachschlagewerke(cut);

        // Eine zweite Zeile dazu, die vorhandene (Typ 9, Stimme 2, Anzahl 3) bleibt stehen.
        ZeileAnlegen(cut);

        cut.Find("form.fs-termin button[type='submit']").Click();
        cut.WaitForState(() => handler.PatchRumpf is not null);

        // Zwei Tripel, und KEINES traegt id oder terminId. Die Fixture-Zeile hat beide
        // gehabt (Id 55, TerminId 7) - `Mindestbesetzung.Aus` hat sie fallen lassen.
        Assert.That(handler.PatchRumpf, Does.Contain("\"mindestbesetzung\":[{"));
        Assert.That(handler.PatchRumpf, Does.Not.Contain("\"terminId\""));
        Assert.That(handler.PatchRumpf, Does.Not.Contain("\"id\""));
        Assert.That(handler.PatchRumpf, Does.Not.Contain("55"));
    }

    /// Legt die Zeile "Flöte · 1. Stimme · mind. 4×" an. Instrumententyp 5 ist der ERSTE der
    /// Liste - hier ausdruecklich gewollt, weil die neue Zeile von der vorhandenen (Typ 9)
    /// unterscheidbar sein muss.
    ///
    /// **Der Klick geht ueber `KlickeErstenEintrag`** - siehe dort (Befund B7).
    private static void ZeileAnlegen(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut)
    {
        cut.Find("input[name='besetzung-typ']").Input("Flöte");
        KlickeErstenEintrag(cut);
        cut.Find("input[name='besetzung-stimme']").Change("1");
        cut.Find("input[name='besetzung-anzahl']").Change("4");
        cut.Find("button.fs-besetzung-hinzu").Click();
        cut.WaitForState(() => cut.FindAll("li.fs-besetzungszeile").Count == 2);
    }

    /// **Der Klick auf den ersten Klapplisteneintrag, wiederholt bis er trifft**
    /// (Befund B7 der Modulpruefung der Terminseite).
    ///
    /// Bisher stand hier ein `WaitForState(… .Count > 0)` und unmittelbar danach ein
    /// frisches `Find(…).Click()`. Das erneute Suchen verkleinert das Fenster (B15 der
    /// Modulpruefung der Terminliste), schliesst es aber nicht: Rendert MudAutocomplete
    /// zwischen dem `Find` und dem `Click` noch einmal - unter Last kommt das vor -, haengt
    /// der gefundene Knoten nicht mehr am Renderbaum, und der Klick wirft aus
    /// `Bunit.AngleSharpExtensions.GetBunitContext`. Gemessen: **ein Fehlschlag in
    /// siebzehn Vollaeufen**, nur im Lauf, der zugleich gebaut hat.
    ///
    /// Die Wiederholung schliesst das Fenster: bUnit wertet die Bedingung nach jedem
    /// Rendervorgang neu aus, gesucht wird also jedes Mal frisch. Ein zweiter Klick auf
    /// denselben Eintrag kann dabei nicht entstehen - sobald einer durchgeht, endet die
    /// Schleife; der Fang greift nur, wenn der Klick den Knoten gar nicht erst erreicht hat.
    /// Bleibt die Liste leer, laeuft der Test wie bisher in seine Zeitgrenze.
    private static void KlickeErstenEintrag(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut)
    {
        cut.WaitForState(() =>
        {
            try
            {
                cut.Find("div.mud-list-item").Click();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        });
    }

    /// Der Entfernen-Fall, ehrlich benannt: Eine geleerte Besetzung geht als leeres Array
    /// hinaus - NICHT als fehlendes Feld. `UpdateTerminDto.Mindestbesetzung` traegt
    /// `FeldPflicht`, ein `null` ergaebe eine 400.
    [Test]
    public void Eine_geleerte_Besetzung_geht_als_leeres_Array_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        WarteAufDasFormular(cut);

        cut.Find("li.fs-besetzungszeile button").Click();   // die einzige Zeile entfernen
        cut.WaitForState(() => cut.FindAll("li.fs-besetzungszeile").Count == 0);
        cut.Find("form.fs-termin button[type='submit']").Click();
        cut.WaitForState(() => handler.PatchRumpf is not null);

        // Der GANZE Rumpf, wie in `Ein_geleertes_Feld_geht_als_null_hinaus`: Damit ist auch
        // das sechzehnte Feld positiv gedeckt UND zugesichert, dass sonst nichts mitgeht.
        Assert.That(handler.PatchRumpf, Is.EqualTo("""{"mindestbesetzung":[]}"""));
    }

    [Test]
    public void Eine_neue_Besetzungszeile_geht_als_Tripel_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        WarteAufDieNachschlagewerke(cut);

        ZeileAnlegen(cut);

        // **"Zeile hinzufügen" speichert den Termin NICHT** - MudButton rendert
        // ButtonType.Button als Voreinstellung. Die benannte Rauheit der Vorlage betrifft
        // nur die EINGABETASTE in einem der drei Felder: Sie loest das umgebende Formular
        // aus, statt die Zeile anzulegen (so schon in der Vorlage, wo `addZeile` an einem
        // type="button" in einem <form> haengt). Dass wenigstens der Knopf selbst nicht
        // speichert, haelt diese Zusicherung fest.
        Assert.That(handler.PatchRumpf, Is.Null);

        cut.Find("form.fs-termin button[type='submit']").Click();
        cut.WaitForState(() => handler.PatchRumpf is not null);

        Assert.That(handler.PatchRumpf,
            Does.Contain("""{"instrumententypId":9,"stimme":2,"anzahl":3}"""));
        Assert.That(handler.PatchRumpf,
            Does.Contain("""{"instrumententypId":5,"stimme":1,"anzahl":4}"""));
    }

    /// Das Datum geht als UTC-Mitternacht hinaus, nicht als lokale Zeit - unter Berlin
    /// waere es sonst der Vortag 22:00Z. Der zweite Testlauf in Aufgabe 6 faehrt darauf.
    [Test]
    public void Ein_geaendertes_Datum_geht_als_UTC_Mitternacht_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        WarteAufDasFormular(cut);

        cut.Find("input[name='datum']").Change("12.04.2026");
        cut.Find("form.fs-termin button[type='submit']").Click();
        cut.WaitForState(() => handler.PatchRumpf is not null);

        Assert.That(handler.PatchRumpf, Does.Contain("\"datum\":\"2026-04-12T00:00:00Z\""));
    }

    /// Der Preis ist BRUTTO und wird in Cent geschickt. `Geldbetrag.VersucheCent` rundet mit
    /// MidpointRounding.AwayFromZero - deckungsgleich mit JavaScripts Math.round; .NETs
    /// Vorgabe rundete zur GERADEN Zahl (Befund der Modulpruefung Kunden in 4c: 634 statt
    /// 635 Euro). Hier wird NICHTS herausgerechnet - die Steuer ist Sache der Rechnung.
    [Test]
    public void Der_Preis_geht_als_Cent_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        WarteAufDasFormular(cut);

        cut.Find("input[name='preis']").Change("634,565");
        cut.Find("form.fs-termin button[type='submit']").Click();
        cut.WaitForState(() => handler.PatchRumpf is not null);

        Assert.That(handler.PatchRumpf, Does.Contain("\"preisCent\":63457"));
    }

    /// **Der Kundenwechsel belegt nur LEERE Felder vor.** Ein gefuelltes Feld wird nie
    /// ueberschrieben - sonst verloere man beim Wechsel des Auftraggebers eine von Hand
    /// eingetragene Abweichung (wortgleich zur Vorlage).
    [Test]
    public void Ein_Kundenwechsel_fuellt_nur_leere_Felder()
    {
        var handler = new ApiHandler();
        handler.Kunden = [Kunde(2, "Ortsamt"), Kunde(4, "Schützenverein", "Festwiese", "17:30", 240)];
        handler.Termin = Fixture() with { Auftrittsort = null, KundeId = null, DauerGesamtMinuten = null };
        var cut = Seite(handler);
        WarteAufDieNachschlagewerke(cut);

        cut.Find("input[name='kunde']").Input("Schützen");
        KlickeErstenEintrag(cut);

        // Leer gewesen -> vorbelegt.
        cut.WaitForState(() => cut.Find("input[name='auftrittsort']").GetAttribute("value") == "Festwiese");
        Assert.That(cut.Find("input[name='dauer-gesamt']").GetAttribute("value"), Is.EqualTo("240"));
        // Gefuellt gewesen -> unveraendert (die Fixture hat 19:00, der Kunde 17:30).
        Assert.That(cut.Find("input[name='auftrittsort-uhrzeit']").GetAttribute("value"), Is.EqualTo("19:00"));
    }

    /// Der Sprungknopf am Kundenfeld - Gegenstueck zu `zielHref` in der Vorlage. `Href`
    /// statt `OnClick` (Lehre 4 aus Plan 3): nur ein echter Verweis ist per Tabulator
    /// erreichbar, und der neue Tab laesst das begonnene Formular stehen.
    [Test]
    public void Neben_dem_Kundenfeld_steht_ein_Sprungknopf()
    {
        var cut = Seite(new ApiHandler());
        WarteAufDasFormular(cut);

        var knopf = cut.FindAll("a[target='_blank']").First(a => a.GetAttribute("href")!.Contains("/kunden/"));
        Assert.That(knopf.GetAttribute("href"), Is.EqualTo("/kunden/4/bearbeiten"));
    }

    /// Kartenlinks neben Treffpunkt und Auftrittsort. Beide Ziele sind reine URL-Schemata;
    /// der Ortstext geht als Suchbegriff mit.
    [Test]
    public void Neben_Treffpunkt_und_Auftrittsort_stehen_Kartenlinks()
    {
        var cut = Seite(new ApiHandler());
        WarteAufDasFormular(cut);

        var ziele = cut.FindAll("a[target='_blank']").Select(a => a.GetAttribute("href")!).ToList();
        Assert.That(ziele, Has.Some.Contains("google.com/maps").And.Some.Contains("Marktplatz"));
        Assert.That(ziele, Has.Some.Contains("maps.apple.com"));
        Assert.That(ziele.Count(z => z.Contains("Vereinsheim")), Is.EqualTo(2));
    }

    /// ABWESENHEITSZUSICHERUNG - vor der Umsetzung schon gruen. SABOTAGE PFLICHT: die
    /// Bedingung um die Kartenlinks entfernen -> dieser Test muss rot werden.
    [Test]
    public void Ohne_Ort_stehen_keine_Kartenlinks()
    {
        var handler = new ApiHandler();
        handler.Termin = Fixture() with { Treffpunkt = null, Auftrittsort = null };
        var cut = Seite(handler);
        WarteAufDasFormular(cut);

        Assert.That(cut.FindAll("a[target='_blank']").Where(a => a.GetAttribute("href")!.Contains("maps")),
            Is.Empty);
    }

    /// **Die Terminart ist Pflicht, steht aber NICHT in `Pflichtfelder`** (das nimmt nur
    /// Zeichenketten) - der Speichern-Knopf bleibt also offen, und das Formular faengt den
    /// Fall selbst ab. Bekannter Punkt 3 der Modulpruefung: Die Meldung erscheint
    /// nachweislich, hatte aber keinen Test.
    ///
    /// `.Input(" ")`, nicht `.Change("")` - das Eingabefeld eines MudAutocomplete hat keinen
    /// `onchange`-Handler (Befund S1-10, am 2026-09-12 gemessen); `ResetValueOnEmptyText`
    /// setzt den Wert bei Leerraum auf null.
    ///
    /// SABOTAGE PFLICHT: den `terminartId is not { } art`-Zweig in `Speichern` entfernen ->
    /// dieser Test muss rot werden (es ginge ein PATCH hinaus).
    [Test]
    public void Ohne_Terminart_sagt_das_Formular_es_und_speichert_nicht()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        WarteAufDieNachschlagewerke(cut);

        cut.Find("input[name='terminart']").Input(" ");
        cut.WaitForState(() => cut.Find("input[name='terminart']").GetAttribute("value") is null or "");

        cut.Find("form.fs-termin button[type='submit']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Bitte eine Terminart auswählen."));

        Assert.That(handler.PatchRumpf, Is.Null);
        Assert.That(handler.Pfade.Any(p => p.StartsWith("PATCH")), Is.False);
    }

    [Test]
    public void Ein_geleerter_Titel_sperrt_das_Speichern()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        WarteAufDasFormular(cut);

        cut.Find("input[name='bezeichnung']").Change("");

        Assert.That(cut.Find("form.fs-termin button[type='submit']").HasAttribute("disabled"), Is.True);
        Assert.That(handler.PatchRumpf, Is.Null);
    }

    /// **Kein `Ladehelfer.Notfalls` am Formular** (nachgereichte Entscheidung 0 vom
    /// 2026-09-12): Der Helfer gehoert an Listen, nie an ein Formular. Faellt eine der drei
    /// Klapplisten aus, stuenden sonst drei leere Auswahlfelder da, ohne dass irgendetwas
    /// sagt warum - dieselbe Sackgasse, die `/termine/neu` in der Modulpruefung der
    /// Terminliste gekostet hat (Befund B1, behoben in fa39b85).
    [Test]
    public void Faellt_eine_Nachschlageliste_aus_sagt_das_Formular_es()
    {
        var handler = new ApiHandler { NachschlagewerkeFehlen = true };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.WaitForState(() => cut.FindAll("form.fs-termin div.mud-alert").Count > 0);
        Assert.That(cut.Find("form.fs-termin div.mud-alert").TextContent,
            Does.Contain("Auswahllisten nicht erreichbar"));
    }

    [Test]
    public void Einen_Termin_ohne_Id_gibt_es_nicht()
    {
        var handler = new NichtGefundenHandler();
        Services.AddSingleton(ApiMit(handler));
        var cut = Render(builder =>
        {
            builder.OpenComponent<MudBlazor.MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<TerminBearbeiten>(1);
            builder.AddComponentParameter(2, nameof(TerminBearbeiten.Id), 999);
            builder.CloseComponent();
        });

        cut.WaitForState(() => cut.FindAll("[role='alert']").Count > 0);
        Assert.That(cut.Find("[role='alert']").TextContent, Does.Contain("existiert nicht"));
    }

    private sealed class NichtGefundenHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent(
                    """{"statusCode":404,"message":"Termin 999 existiert nicht","error":"Not Found"}"""),
            });
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));
        var cut = Render(builder =>
        {
            builder.OpenComponent<MudBlazor.MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<TerminBearbeiten>(1);
            builder.AddComponentParameter(2, nameof(TerminBearbeiten.Id), 7);
            builder.CloseComponent();
        });

        cut.WaitForState(() => cut.FindAll("[role='alert']").Count > 0);
        Assert.That(cut.Find("[role='alert']").TextContent, Is.Not.Empty);
    }

    /// **Der Reiter kommt nach dem Laden zur Ruhe.** `TerminZusagen` ruft der
    /// Elternkomponente zurueck (`Geaendert` -> `ZahlenLaden`), und die ruft
    /// `StateHasChanged()` - die Stelle, an der ein Kreis entstehen koennte
    /// (Befund S2-4 der Vorabpruefung). Zwei Schnitte stehen dagegen: `Laden()` meldet gar
    /// nichts, und `OnParametersSetAsync` laedt nur bei geaenderter Id. Dieser Test ist der
    /// einzige, der die Kombination ueberhaupt erreicht - die Tests in `TerminZusagenTests`
    /// rendern die Komponente OHNE Rueckruf.
    ///
    /// **Was dieser Test wirklich unterscheidet** (Modulpruefung, bekannter Punkt 6): Er
    /// trennt zuverlaessig "Laden() meldet" (3) von "Laden() meldet nicht" (2), haelt also
    /// Schnitt 2 fest. Schnitt 1 haelt er NICHT fest - ohne ihn bleibt die Zahl bei 2. Und
    /// mit beiden Schnitten fort steht sie bei 3, auch nach fuenf Sekunden: Ein Kreis
    /// entsteht in bUnit ohnehin nicht, weil der abgemeldete Reiter die Rueckkopplung
    /// unterbricht. Siehe den
    /// ausfuehrlichen Kommentar an `TerminZusagen.zuletztGeladen`.
    ///
    /// Die Zahl 2 ist keine Schaetzung: **einmal** holt die Seite die Zusagen fuer ihre
    /// Zaehler (entschiedener Punkt 2), **einmal** der Reiter beim Oeffnen. Meldete
    /// `Laden()` weiterhin an die Elternkomponente, waere es mindestens 3 - und bei einer
    /// echten Schleife liefe die Zahl davon, bis die Zeitgrenze greift.
    ///
    /// SABOTAGE: `Laden()` wieder mit `await Geaendert.InvokeAsync()` enden lassen -> rot
    /// (3 statt 2). Die Gegenprobe "Waechter `if (zuletztGeladen == TerminId) return;`
    /// entfernen" laesst diesen Test gruen - gemessen, siehe oben; sie ist deshalb KEINE
    /// Pflichtsabotage, sondern der Beleg dafuer, dass Schnitt 1 hier nicht gedeckt ist.
    [Test]
    public void Der_Zusagen_Reiter_kommt_nach_dem_Laden_zur_Ruhe()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Zusagen")).Click();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        int Zusagenabfragen() => handler.Pfade.Count(p => p == "GET /api/termine/7/zusagen");
        Assert.That(Zusagenabfragen(), Is.EqualTo(2),
            "einmal fuer die Zaehler der Seite, einmal fuer den Reiter - mehr nicht");

        // Und es bleibt dabei: ein weiterer Reiterwechsel hin und zurueck laedt den
        // Reiter genau einmal neu (er wird aus dem Baum genommen und neu aufgebaut),
        // nicht mehrfach.
        cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Stammdaten")).Click();
        cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Zusagen")).Click();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        Assert.That(Zusagenabfragen(), Is.EqualTo(3));
    }

    /// Und der Zaehler am Reiter zieht nach einer BENUTZERAKTION wirklich nach - das ist
    /// der Zweck des Rueckrufs, der oben gerade NICHT beim blossen Laden feuern soll.
    /// Ohne diesen Test waere der Schnitt aus Schritt 4 zu scharf, ohne dass es auffiele:
    /// Ein `Geaendert`, das nirgends mehr feuert, liesse `Der_Zusagen_Reiter_kommt_…_zur_Ruhe`
    /// ebenfalls gruen.
    /// SABOTAGE PFLICHT: In `Anfragen` `NeuLadenUndMelden()` durch `Laden()` ersetzen ->
    /// dieser Test muss rot werden (der Reiter zeigt drei Zeilen, der Zaehler bleibt bei 2).
    [Test]
    public void Eine_Anfrage_im_Zusagen_Reiter_fuehrt_den_Zaehler_nach()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Zusagen (2)"));

        cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Zusagen")).Click();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        // Mitglied 33 ist das einzige ohne Zusage - siehe die Fixture oben.
        cut.Find("input[name='musiker']").Input("Zora");
        KlickeErstenEintrag(cut);
        cut.Find("button.fs-zusage-anfragen").Click();

        cut.WaitForState(() => cut.Markup.Contains("Zusagen (3)"));
        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(3));
    }

    /// Ueber die beiden Erzeugen-Knoepfe, nicht ueber das Wort im Markup (Befund S1-12):
    /// "Rechnung" steht in einer Ueberschrift, im Reitertitel und in jeder Fehlermeldung;
    /// die Wartebedingung noch einmal als Zusicherung zu wiederholen prueft ohnehin nichts.
    [Test]
    public void Mit_Preis_gibt_es_einen_Abrechnungsreiter_mit_beiden_Vorgaengen()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Abrechnung")).Click();
        cut.WaitForState(() => cut.FindAll("button.fs-spielauftrag-erzeugen").Count > 0);

        Assert.That(cut.FindAll("button.fs-spielauftrag-erzeugen"), Is.Not.Empty);
        Assert.That(cut.FindAll("button.fs-rechnung-erzeugen"), Is.Not.Empty);
    }

    /// **Der kostenlose Auftritt** - die benannte Abweichung von der Vorlage
    /// (Entscheidung des Nutzers vom 2026-09-12). Der Reiter ist da und traegt den
    /// Spielauftrag, weil SpielauftraegeService.Create einen Vertrag fuer PreisCent 0
    /// ausdruecklich anlegt; die Rechnung fehlt, weil RechnungenService.Create sie
    /// ablehnt. Die Vorlage blendet an dieser Stelle den GANZEN Reiter aus und macht den
    /// Vertrag damit unerreichbar.
    [Test]
    public void Bei_Preis_null_gibt_es_den_Spielauftrag_aber_keine_Rechnung()
    {
        var handler = new ApiHandler();
        handler.Termin = Fixture() with { PreisCent = 0 };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Abrechnung")).Click();
        cut.WaitForState(() => cut.FindAll("button.fs-spielauftrag-erzeugen").Count > 0);

        Assert.That(cut.FindAll("button.fs-spielauftrag-erzeugen"), Is.Not.Empty);
        Assert.That(cut.FindAll("button.fs-rechnung-erzeugen"), Is.Empty);
        // Und der Grund steht da, statt dass die Rechnung stumm fehlt.
        Assert.That(cut.Markup, Does.Contain("kostenlos"));
    }

    /// ABWESENHEITSZUSICHERUNG - vor der Umsetzung schon gruen. SABOTAGE PFLICHT: die
    /// Bedingung `PreisCent: not null` entfernen -> dieser Test muss rot werden.
    /// Ohne JEDEN Preis gibt es weder Vertrag noch Rechnung: Beide Services lehnen einen
    /// Termin ohne Preis ab.
    [Test]
    public void Ohne_Preis_gibt_es_keinen_Abrechnungsreiter()
    {
        var handler = new ApiHandler();
        handler.Termin = Fixture() with { PreisCent = null };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(cut.FindAll("[role=tab]").Select(t => t.TextContent.Trim()),
            Has.None.Contains("Abrechnung"));
    }
    // -- Ins naechste Jahr kopieren (Nutzer am 2026-10-03) ---------------------------
    //
    // Der Knopf steht in den Seitenaktionen des geoeffneten Termins. Die Rueckfrage davor
    // ist kein Schmuck: **Termine lassen sich in Fortissimo nicht loeschen** - ein
    // versehentlicher Klick erzeugte einen Datensatz, den man nur noch stornieren kann.
    // Sie nennt ausserdem das errechnete Zieldatum, das sonst niemand im Kopf hat
    // (gleicher Wochentag, nicht gleicher Kalendertag).

    [Test]
    public void Der_Termin_bietet_das_Kopieren_ins_naechste_Jahr_an()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(cut.FindAll("button.fs-termin-kopieren"), Has.Count.EqualTo(1));
    }

    /// Die Rueckfrage nennt das Zieldatum - und zwar das nach der Wochentagsregel
    /// errechnete. Der Quelltermin ist Sonntag, der 05.04.2026; ein Jahr spaeter faellt der
    /// 05.04. auf einen Montag, der naechstgelegene Sonntag ist der **04.04.2027**.
    [Test]
    public void Die_Rueckfrage_nennt_das_errechnete_Zieldatum()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.Find("button.fs-termin-kopieren").Click();

        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);
        var text = cut.Find("div.mud-dialog").TextContent;
        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("04.04.2027"));
            Assert.That(text, Does.Contain("Sonntag"));
            Assert.That(handler.Kopieraufrufe, Is.Zero, "vor dem Bestaetigen passiert nichts");
        });
    }

    /// Der bestaetigende Knopf ist **nicht rot**. Die Rueckfrage steht hier nicht vor einem
    /// Loeschen, sondern vor einer Neuanlage - sie gibt es nur, weil Termine sich nicht
    /// loeschen lassen. Rot warnte vor einer Gefahr, die es nicht gibt.
    [Test]
    public void Der_Kopierknopf_in_der_Rueckfrage_ist_nicht_rot()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.Find("button.fs-termin-kopieren").Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);

        var knopf = cut.FindAll("div.mud-dialog button").First(b => b.TextContent.Contains("Kopieren"));
        Assert.That(knopf.ClassName, Does.Not.Contain("mud-button-filled-error"));
    }

    /// Nach dem Bestaetigen: EIN Aufruf, und die Seite steht im NEUEN Termin (88), nicht
    /// mehr im alten (7).
    [Test]
    public void Nach_dem_Bestaetigen_oeffnet_sich_der_neue_Termin()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.Find("button.fs-termin-kopieren").Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);
        cut.FindAll("div.mud-dialog button").First(b => b.TextContent.Contains("Kopieren")).Click();

        cut.WaitForState(() => handler.Kopieraufrufe == 1);
        var navigation = Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        Assert.Multiple(() =>
        {
            Assert.That(handler.Pfade, Does.Contain("POST /api/termine/7/kopie"));
            Assert.That(navigation.Uri, Does.EndWith("/termine/88/bearbeiten"));
        });
    }

    /// Abbrechen heisst abbrechen - kein Aufruf, keine Navigation.
    [Test]
    public void Ein_Abbruch_legt_nichts_an()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        var vorher = Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().Uri;

        cut.Find("button.fs-termin-kopieren").Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);
        cut.FindAll("div.mud-dialog button").First(b => b.TextContent.Contains("Abbrechen")).Click();

        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 0);
        Assert.Multiple(() =>
        {
            Assert.That(handler.Kopieraufrufe, Is.Zero);
            Assert.That(Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().Uri,
                        Is.EqualTo(vorher));
        });
    }

    /// <summary>The page names the deleted customer in the header and next to the empty field.</summary>
    [Test]
    public void Der_Name_eines_geloeschten_Kunden_steht_am_Termin()
    {
        var handler = new ApiHandler();
        handler.Termin = handler.Termin with { KundeId = null, KundeName = "Gelöschter Verein" };
        var cut = Seite(handler);

        WarteAufDasFormular(cut);
        Assert.That(cut.Markup, Does.Contain("Früherer Kunde (gelöscht): Gelöschter Verein"));
    }
}
