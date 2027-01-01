using Microsoft.AspNetCore.Components;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Ausruestungsgegenstaende;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Kunden;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Musikstuecke;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Shared.Termine;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Tests.Bausteine;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Die Testklasse heisst `DateibrowserTests`, nicht `DateienTests`: Letzteres laege zu nah
/// an `DateilisteTests` und sagte weniger. Der Seitentyp selbst wird ueberall voll
/// qualifiziert geschrieben - `Fortissimo.Web.Seiten.Verwaltung.Dateien` steht neben
/// `Fortissimo.Web.Bausteine.Dateien` (dem JS-Interop-Dienst), und ein blosses `Dateien`
/// waere mit beiden usings mehrdeutig.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class DateibrowserTests : SeitenTestBasis
{
    /// Der Handler unterscheidet die beiden Stammdaten-Schluessel (Regel 7 der Testbasis):
    /// `dateikategorien` und `ausruestungstypen` liefern VERSCHIEDENE Listen. Beantwortete
    /// er beide gleich, koennte man die zwei Aufrufe vertauschen, ohne dass ein Test es
    /// merkt - und die Spalte "Verknüpft mit" zeigte dann eine Dateikategorie als
    /// Ausruestungstyp an.
    ///
    /// Er wertet ausserdem `nurFreie` aus, indem er es gar nicht erst beantwortet: Die
    /// Zusicherung `Die_Seite_holt_ALLE_Dateien…` liest die aufgezeichneten Pfade. Ein
    /// Handler, der jede Form gleich beantwortet, traegt sie nicht.
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<(HttpMethod V, string A)> Anfragen { get; } = [];

        /// Pfadstuecke, bei denen der Handler einen Verbindungsabbruch wirft - so laesst
        /// sich der Ausfall genau EINER Nebenliste herbeifuehren.
        public HashSet<string> Fallen { get; } = [];

        public List<DateianhangDto> Dateien { get; set; } = [];

        /// Der Rumpf der ZULETZT geschickten Anfrage, roh. Die Sammelaktionen tragen ihre
        /// Id-Liste darin, und genau die ist der Gegenstand ihrer Zusicherungen - der Pfad
        /// allein sagt nicht, WELCHE Dateien gemeint waren.
        public string Rumpf { get; private set; } = "";

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            var pfad = a.RequestUri!.PathAndQuery;
            Anfragen.Add((a.Method, pfad));
            if (Fallen.Any(f => pfad.Contains(f)))
                throw new HttpRequestException("Verbindung fehlgeschlagen");

            // Synchron gelesen: Der Handler ist selbst synchron, und der Inhalt liegt als
            // fertiger String im Speicher - hier wartet nichts auf ein Netz.
            if (a.Content is not null) Rumpf = a.Content.ReadAsStringAsync(ct).Result;

            // VOR dem StartsWith("/api/dateianhaenge") darunter: Jenes faenge die beiden
            // Sammelpfade mit ab und beantwortete sie mit einer Dateiliste.
            if (pfad.EndsWith("/dateianhaenge/kategorie") || pfad.EndsWith("/dateianhaenge/loeschen"))
                return Task.FromResult(Antwort(new SammelErgebnisDto(2)));

            if (a.Method == HttpMethod.Delete) return Task.FromResult(Antwort(new { success = true }));
            if (pfad.Contains("/download")) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new ByteArrayContent([1, 2, 3]) });
            if (pfad.Contains("/stammdaten/dateikategorien"))
                return Task.FromResult(Antwort(new List<StammdatenWertDto>
                    { new(9, 4, "Noten", 10, true), new(12, 4, "Verträge", 20, true) }));
            if (pfad.Contains("/stammdaten/ausruestungstypen"))
                return Task.FromResult(Antwort(new List<StammdatenWertDto>
                    { new(51, 7, "Hut", 10, true), new(52, 7, "Jacke", 20, true) }));
            if (pfad.StartsWith("/api/dateianhaenge")) return Task.FromResult(Antwort(Dateien));
            if (pfad.StartsWith("/api/mitglieder")) return Task.FromResult(Antwort(new List<MitgliedDto> { Mitglied() }));
            if (pfad.StartsWith("/api/musikstuecke")) return Task.FromResult(Antwort(new List<MusikstueckDto> { Stueck() }));
            if (pfad.StartsWith("/api/ausruestungsgegenstaende"))
                return Task.FromResult(Antwort(new List<AusruestungsgegenstandDto> { Gegenstand() }));
            if (pfad.StartsWith("/api/termine")) return Task.FromResult(Antwort(new List<TerminMitVorgaengenDto> { Termin() }));
            if (pfad.StartsWith("/api/kunden")) return Task.FromResult(Antwort(new List<KundeDto> { Kunde() }));
            return Task.FromResult(Antwort(Array.Empty<int>()));
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    // -- Fixtures. Fixture-Regel: keine Id ist 1, keine zwei Ids sind gleich, jedes Feld
    //    traegt einen Wert, den ein Standardwert nicht haette. Die vier zusammengesetzten
    //    DTOs sind aus MitgliederTests, MusikstueckeTests, AusruestungTests,
    //    TerminlisteTests und KundenTests uebernommen, mit den Ids 41 / 62 / 73 / 84 / 95.
    private static MitgliedDto Mitglied() => new(
        41, "M-041", 2, "Anna", "Meier", 3, new DateTime(1994, 7, 2, 0, 0, 0, DateTimeKind.Utc),
        "Hauptstraße 3", "28195", "Bremen", "0421 111", "anna@example.org", 6,
        new DateTime(2015, 3, 1, 0, 0, 0, DateTimeKind.Utc), null, 8, 21,
        new DateTime(2015, 3, 1, 0, 0, 0, DateTimeKind.Utc), true, true, 900L, 14, 15, false,
        [], [new ProbenreiheZeileDto(41, 11)]);

    private static MusikstueckDto Stueck() => new(
        62, 4711L, "Alte Kameraden", "Carl Teike", "Hans Arrangeur", "Musikverlag Nord", 41, 53,
        true, 5, 4, "4/4", "B-Dur", new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc));

    /// `AusruestungstypId` ist **52** - der ZWEITE der beiden Ausruestungstypen. Mit dem
    /// ersten (51) bliebe die Zusicherung "Ausrüstung: Jacke (INV-0073)" auch dann gruen,
    /// wenn die Aufloesung die Id ignorierte und stumpf den ersten Eintrag naehme
    /// (Fixture-Regel; genau der 4c-Fund, den nur Nachrechnen gefunden hat).
    private static AusruestungsgegenstandDto Gegenstand() => new(
        73, 52, 7, "Größe 52", "INV-0073", new DateTime(2024, 5, 6, 0, 0, 0, DateTimeKind.Utc),
        12000, 41, new DateTime(2025, 1, 7, 0, 0, 0, DateTimeKind.Utc), false,
        new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc));

    private static TerminMitVorgaengenDto Termin() => new(
        84, 700L, "Osterumzug 2026", new DateTime(2026, 4, 6, 10, 0, 0, DateTimeKind.Utc), 8, 95, 50000,
        TerminStatus.BESTAETIGT, true, "Marktplatz", "19:00", "Halle", "18:00", 180, 90, "Ablauf",
        new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc), null,
        new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc), [],
        new TerminSpielauftragDto(SpielauftragStatus.VERSENDET), new TerminRechnungDto(RechnungStatus.BEZAHLT));

    private static KundeDto Kunde() => new(
        95, 900L, "Ortsamt Mitte", KundeStatus.KUNDE, "Frau Dahlke", "Deichweg 3", "28199", "Bremen",
        "0421 123456", "kontakt@ortsamt.example", "Festplatz", "14:00", "Vereinsheim", "13:15",
        "Einmarsch, drei Stücke, Ausmarsch", 180, 45, new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc));

    /// `HochgeladenAm` ist **23:45 UTC** - in Berlin ist das der **NAECHSTE** Tag
    /// (18.02.). Nur mit einer solchen Uhrzeit unterscheidet der Test `Anzeige.Zeitpunkt`
    /// (rechnet nach Europe/Berlin um) von `Anzeige.Tagesdatum` (tut es nicht); mit 13:45
    /// lieferten beide buchstabengleich dasselbe, und die Zusicherung belegte das Gegenteil
    /// dessen, was ihr Kommentar behauptete (Befund S1-7).
    /// Seit v3.1.0 traegt der Anhang eine LISTE von Verknuepfungen; `typ`/`entityId` null
    /// heisst weiterhin "freier Ablagebereich", jetzt als leere Liste.
    private static DateianhangDto Anhang(int id, string name, string? typ, int? entityId,
        int kategorie = 9, string mime = "application/pdf", int groesse = 3072) =>
        new(id, name, mime, groesse, $"key-{id}", kategorie, 21,
            new DateTime(2026, 2, 17, 23, 45, 0, DateTimeKind.Utc),
            typ is not null && entityId is not null
                ? [new VerknuepfungZeileDto(1000 + id, typ, entityId.Value)]
                : []);

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(ApiHandler handler)
    {
        Services.AddSingleton(ApiMit(handler));
        var modul = JSInterop.SetupModule("./dateien.js");
        modul.Setup<string>("objektadresse", _ => true).SetResult("blob:http://x/5");
        modul.SetupVoid("gibFrei", _ => true).SetVoidResult();
        modul.SetupVoid("speichere", _ => true).SetVoidResult();
        return MitDialogen<Fortissimo.Web.Seiten.Verwaltung.Dateien>();
    }

    [Test]
    public void Die_Seite_holt_ALLE_Dateien_nicht_nur_die_freien()
    {
        var handler = new ApiHandler { Dateien = [Anhang(31, "Satzung.pdf", null, null)] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        // Abwesenheitszusicherung: `nurFreie=true` waere /dokumente, nicht /dateien.
        Assert.Multiple(() =>
        {
            Assert.That(handler.Anfragen.Any(x => x.A == "/api/dateianhaenge"), Is.True);
            Assert.That(handler.Anfragen.Any(x => x.A.Contains("nurFreie")), Is.False);
        });
    }

    [TestCase(null, null, "Allgemein")]
    [TestCase("Mitglied", 41, "Mitglied: Anna Meier")]
    [TestCase("Mitglied", 99, "Mitglied #99")]
    [TestCase("Musikstueck", 62, "Musikstück: Alte Kameraden")]
    [TestCase("Ausruestungsgegenstand", 73, "Ausrüstung: Jacke (INV-0073)")]
    [TestCase("Ausruestungsgegenstand", 99, "Ausrüstung #99")]
    [TestCase("Termin", 84, "Termin: Osterumzug 2026")]
    [TestCase("Kunde", 95, "Kunde: Ortsamt Mitte")]
    [TestCase("Unbekannt", 7, "Unbekannt #7")]
    public void Die_Verknuepfung_wird_in_einen_Namen_aufgeloest(string? typ, int? id, string erwartet)
    {
        var handler = new ApiHandler { Dateien = [Anhang(31, "Anhang.pdf", typ, id)] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        // Ueber die Zelle, nicht ueber den Zeilentext: Eine Zusicherung auf die ganze Zeile
        // traefe auch, wenn der Name in der falschen Spalte staende.
        Assert.That(cut.Find("td[data-label='Verknüpft mit']").TextContent.Trim(), Is.EqualTo(erwartet));
    }

    [Test]
    public void Die_fuenf_sichtbaren_Spalten_stehen_in_der_Reihenfolge_der_Vorlage()
    {
        var handler = new ApiHandler
        {
            Dateien = [Anhang(31, "Satzung.pdf", null, null, kategorie: 12, groesse: 2048)],
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        // `td[data-label]` seit der Mehrfachauswahl (2026-09-20): MudTable stellt jeder
        // Zeile eine Zelle mit dem Kontrollkaestchen voran, und die verschoebe hier jeden
        // Index um eins. Das `data-label` schreibt `MudTd` aus dem Spaltentitel - es haben
        // also genau die INHALTSspalten, von denen dieser Test handelt.
        var zellen = cut.FindAll("tbody tr td[data-label]").Select(z => z.TextContent.Trim()).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(zellen[0], Is.EqualTo("Satzung.pdf"));
            Assert.That(zellen[1], Is.EqualTo("Verträge"));
            Assert.That(zellen[2], Is.EqualTo("Allgemein"));
            // `Dateigroesse.Text` mit fester Kultur - unter en_US stand hier vor 4c "2.0 kB".
            Assert.That(zellen[3], Is.EqualTo("2,0 kB"));
            // HochgeladenAm ist ein ZEITSTEMPEL, kein Kalendertag: **23:45 UTC ist in
            // Berlin der 18.02.**, nicht der 17. Ein `Anzeige.Tagesdatum` staende hier auf
            // dem falschen Tag - und genau das unterscheidet diese Zusicherung.
            Assert.That(zellen[4], Is.EqualTo("18.02.2026"));
        });
    }

    [Test]
    public void Die_verborgenen_Spalten_tragen_die_uebrigen_DTO_Felder()
    {
        var handler = new ApiHandler
        {
            Dateien = [Anhang(31, "Marsch.mp3", "Kunde", 95, kategorie: 12, mime: "audio/mpeg")],
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        SpalteEinblenden<DateianhangDto>(cut, "MIME-Typ");
        SpalteEinblenden<DateianhangDto>(cut, "Speicherschlüssel");
        SpalteEinblenden<DateianhangDto>(cut, "Entitäts-Id");

        // Je Zelle statt ueber den Zeilentext: "95" stuende sonst auch dann in der Zeile,
        // wenn es die Kategorie-Id waere und die Entitaets-Id leer bliebe.
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("td[data-label='MIME-Typ']").TextContent.Trim(), Is.EqualTo("audio/mpeg"));
            Assert.That(cut.Find("td[data-label='Speicherschlüssel']").TextContent.Trim(), Is.EqualTo("key-31"));
            Assert.That(cut.Find("td[data-label='Entitäts-Id']").TextContent.Trim(), Is.EqualTo("95"));
        });
    }

    [Test]
    public void Ein_PDF_bekommt_Anzeigen_eine_Tondatei_Abspielen_und_sonst_keines_von_beiden()
    {
        var handler = new ApiHandler
        {
            Dateien =
            [
                Anhang(31, "Satzung.pdf", null, null),
                Anhang(32, "Marsch.mp3", null, null, mime: "audio/mpeg"),
                Anhang(33, "Liste.xlsx", null, null, mime: "application/vnd.ms-excel"),
            ],
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        var zeilen = cut.FindAll("tbody tr");
        Assert.Multiple(() =>
        {
            Assert.That(zeilen[0].QuerySelectorAll("button.fs-anzeigen"), Has.Count.EqualTo(1));
            Assert.That(zeilen[1].QuerySelectorAll("button.fs-abspielen"), Has.Count.EqualTo(1));
            Assert.That(zeilen[2].QuerySelectorAll("button.fs-anzeigen"), Is.Empty);
            Assert.That(zeilen[2].QuerySelectorAll("button.fs-abspielen"), Is.Empty);
        });
    }

    /// Befund B-02: Der Zeilenklick oeffnet die METADATEN, nicht die Datei. Vorher tat er
    /// dasselbe wie der Anzeigen-Knopf daneben - damit war der Knopf sinnlos und die
    /// Metadaten ueberhaupt nicht erreichbar.
    [Test]
    public void Der_Zeilenklick_fuehrt_auf_die_Metadaten_Seite()
    {
        var handler = new ApiHandler { Dateien = [Anhang(31, "Satzung.pdf", null, null)] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.Find("tbody tr").Click();

        Assert.Multiple(() =>
        {
            // Kein Herunterladen und keine Vorschau: Der Klick fuehrt auf das Formular.
            // Seit dem 2026-09-15 ist das eine SEITE, kein Dialog - mit dem Rueckweg in
            // der Adresse, weil die Dateiliste in einem Dutzend Seiten steckt.
            var navigation = (Bunit.TestDoubles.BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
            Assert.That(navigation.Uri, Does.Contain("/dateien/31/bearbeiten"));
            Assert.That(navigation.Uri, Does.Contain("zurueck="));
            Assert.That(cut.FindAll("iframe"), Is.Empty);
            Assert.That(handler.Anfragen.Any(x => x.A == "/api/dateianhaenge/31/download"), Is.False);
        });
    }

    /// Das Anzeigen bleibt am Knopf, der genau dafuer da ist.
    [Test]
    public void Der_Anzeigen_Knopf_oeffnet_weiterhin_die_Vorschau()
    {
        var handler = new ApiHandler { Dateien = [Anhang(31, "Satzung.pdf", null, null)] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.Find("button.fs-anzeigen").Click();

        cut.WaitForState(() => cut.FindAll("iframe").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("iframe").GetAttribute("src"), Is.EqualTo("blob:http://x/5"));
            // Pfadzusicherung (Regel 9): 31, nicht 1.
            Assert.That(handler.Anfragen.Any(x => x.A == "/api/dateianhaenge/31/download"), Is.True);
        });
    }

    [Test]
    public void Der_Herunterladen_Knopf_speichert_eine_sonstige_Datei()
    {
        var handler = new ApiHandler
        {
            Dateien = [Anhang(33, "Liste.xlsx", null, null, mime: "application/vnd.ms-excel")],
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        // Seit Befund B-02 fuehrt der Zeilenklick auf die Metadaten - eine .xlsx laedt man
        // ueber ihren eigenen Knopf herunter, so wie jede andere Datei auch.
        cut.FindAll("button").Single(b => b.TextContent.Contains("Herunterladen")).Click();

        cut.WaitForState(() => JSInterop.Invocations.Any(i => i.Identifier == "speichere"));
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("iframe"), Is.Empty);
            // Pfadzusicherung (Regel 9): 33, nicht 1.
            Assert.That(handler.Anfragen.Any(x => x.A == "/api/dateianhaenge/33/download"), Is.True);
        });
    }

    [Test]
    public void Der_Loeschknopf_loest_KEINEN_Zeilenklick_aus()
    {
        var handler = new ApiHandler { Dateien = [Anhang(31, "Satzung.pdf", null, null)] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.FindAll("tbody tr button").First(b => b.TextContent.Contains("Löschen")).Click();

        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("div.mud-dialog").TextContent, Does.Contain("wirklich gelöscht"));
            // Ohne @onclick:stopPropagation waere hier ZUSAETZLICH die Vorschau offen
            // (bUnits Click() laesst Ereignisse aufsteigen - in 4c gemessen).
            Assert.That(cut.FindAll("iframe"), Is.Empty);
        });
    }

    [Test]
    public void Nach_dem_Loeschen_wird_die_Liste_neu_geholt()
    {
        var handler = new ApiHandler { Dateien = [Anhang(31, "Satzung.pdf", null, null)] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        var vorher = handler.Anfragen.Count(x => x.A == "/api/dateianhaenge");

        cut.FindAll("tbody tr button").First(b => b.TextContent.Contains("Löschen")).Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);
        cut.FindAll("div.mud-dialog button").First(b => b.TextContent.Contains("Löschen")).Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Delete));
        cut.WaitForState(() => handler.Anfragen.Count(x => x.A == "/api/dateianhaenge") == vorher + 1);
        // Pfadzusicherung: 31, nicht 1.
        Assert.That(handler.Anfragen.Single(x => x.V == HttpMethod.Delete).A,
            Is.EqualTo("/api/dateianhaenge/31"));
    }

    [Test]
    public void Der_Kategoriefilter_blendet_die_uebrigen_Dateien_aus()
    {
        var handler = new ApiHandler
        {
            Dateien =
            [
                Anhang(31, "Satzung.pdf", null, null, kategorie: 12),
                Anhang(32, "Marsch.mp3", null, null, kategorie: 9, mime: "audio/mpeg"),
            ],
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        cut.Find("input[name='kategoriefilter']").Input(" ");
        // Im Popover suchen, nicht im ganzen Baum (Befund S1-6): MudAutocomplete portalt
        // seine Klappliste dorthin, und `div.mud-list-item` traefe sonst auch Eintraege
        // anderer Menues.
        cut.WaitForState(() => cut.FindAll("div.mud-popover div.mud-list-item").Count >= 2);
        cut.FindAll("div.mud-popover div.mud-list-item").First(e => e.TextContent.Contains("Verträge")).Click();

        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.That(cut.Find("td[data-label='Dateiname']").TextContent.Trim(), Is.EqualTo("Satzung.pdf"));
    }

    [Test]
    public void Faellt_eine_Nebenliste_aus_steht_die_Id_statt_des_Namens()
    {
        var handler = new ApiHandler { Dateien = [Anhang(31, "Anhang.pdf", "Mitglied", 41)] };
        handler.Fallen.Add("/api/mitglieder");

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        Assert.Multiple(() =>
        {
            // Die Seite steht - `Notfalls` faengt den Ausfall.
            Assert.That(cut.Find("td[data-label='Verknüpft mit']").TextContent.Trim(), Is.EqualTo("Mitglied #41"));
            Assert.That(cut.FindAll("div[role='alert']"), Is.Empty);
        });
    }

    [Test]
    public void Faellt_die_Kategorienliste_aus_meldet_die_Seite_es()
    {
        var handler = new ApiHandler { Dateien = [Anhang(31, "Anhang.pdf", null, null)] };
        handler.Fallen.Add("/stammdaten/dateikategorien");

        var cut = Seite(handler);

        // Sie speist das FILTERFELD, nicht nur eine Spalte - ein stummes Auswahlfeld ist
        // der 4d-Befund 0b. Deshalb laeuft sie MIT im Hauptblock und ihr Ausfall meldet sich.
        cut.WaitForState(() => cut.FindAll("div[role='alert']").Count == 1);
        Assert.That(cut.Find("div[role='alert']").TextContent,
            Does.Contain("Die Daten konnten nicht geladen werden."));
    }

    /// Befund B5: `Die_verborgenen_Spalten_tragen_die_uebrigen_DTO_Felder` prueft drei der
    /// sieben. Die Sabotage "Spalte «Hochgeladen von» gestrichen, Spalte «Id» durch eine
    /// Attrappe ersetzt" blieb gruen. Hier stehen die uebrigen VIER, jede an ihrer Zelle.
    [Test]
    public void Auch_die_uebrigen_vier_verborgenen_Spalten_stehen_zur_Verfuegung()
    {
        var handler = new ApiHandler
        {
            Dateien = [Anhang(31, "Marsch.mp3", "Kunde", 95, kategorie: 12, mime: "audio/mpeg")],
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        SpalteEinblenden<DateianhangDto>(cut, "Id");
        SpalteEinblenden<DateianhangDto>(cut, "Entitätstyp");
        SpalteEinblenden<DateianhangDto>(cut, "Kategorie-Id");
        SpalteEinblenden<DateianhangDto>(cut, "Hochgeladen von");

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("td[data-label='Id']").TextContent.Trim(), Is.EqualTo("31"));
            Assert.That(cut.Find("td[data-label='Entitätstyp']").TextContent.Trim(), Is.EqualTo("Kunde"));
            Assert.That(cut.Find("td[data-label='Kategorie-Id']").TextContent.Trim(), Is.EqualTo("12"));
            // `HochgeladenVonUserId` ist in der Fixture 21 - kein Standardwert.
            Assert.That(cut.Find("td[data-label='Hochgeladen von']").TextContent.Trim(), Is.EqualTo("21"));
        });
    }

    /// Befund B5, zweite Haelfte: Beide `Sortwert` waren strukturell ungeprueft - ohne sie
    /// sortiert MudTable nach der ANZEIGEzeichenkette, und "1,0 MB" staende vor "2,0 kB".
    /// Die Fixture ist genau darauf gebaut: Die kleinere Datei hat die groessere
    /// Anfangsziffer, die Zeilen kommen in der falschen Reihenfolge herein.
    [Test]
    public void Die_Groesse_sortiert_nach_Bytes_nicht_nach_der_Anzeige()
    {
        var handler = new ApiHandler
        {
            Dateien =
            [
                Anhang(31, "Gross.pdf", null, null, groesse: 1024 * 1024),
                Anhang(32, "Klein.pdf", null, null, groesse: 2048),
            ],
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        cut.FindAll("th button.fs-sortknopf").First(b => b.TextContent.Contains("Größe")).Click();

        cut.WaitForState(() => cut.FindAll("td[data-label='Dateiname']")[0].TextContent.Trim() == "Klein.pdf");
        var namen = cut.FindAll("td[data-label='Dateiname']").Select(z => z.TextContent.Trim()).ToList();
        Assert.Multiple(() =>
        {
            // 2,0 kB vor 1,0 MB - nach der Zeichenkette waere es umgekehrt.
            Assert.That(namen[0], Is.EqualTo("Klein.pdf"));
            Assert.That(namen[1], Is.EqualTo("Gross.pdf"));
        });
    }

    /// Dasselbe fuer den Zeitstempel: Nach der Anzeige ("01.12.2026" vor "31.01.2026")
    /// staende der spaetere Tag zuerst.
    [Test]
    public void Hochgeladen_am_sortiert_nach_dem_Zeitpunkt_nicht_nach_der_Anzeige()
    {
        var handler = new ApiHandler
        {
            Dateien =
            [
                new(31, "Dezember.pdf", "application/pdf", 3072, "key-31", 9, 21,
                    new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc), []),
                new(32, "Januar.pdf", "application/pdf", 3072, "key-32", 9, 21,
                    new DateTime(2026, 1, 31, 9, 0, 0, DateTimeKind.Utc), []),
            ],
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        cut.FindAll("th button.fs-sortknopf").First(b => b.TextContent.Contains("Hochgeladen am")).Click();

        cut.WaitForState(() => cut.FindAll("td[data-label='Dateiname']")[0].TextContent.Trim() == "Januar.pdf");
        var namen = cut.FindAll("td[data-label='Dateiname']").Select(z => z.TextContent.Trim()).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(namen[0], Is.EqualTo("Januar.pdf"));
            Assert.That(namen[1], Is.EqualTo("Dezember.pdf"));
        });
    }

    /// Befund B2: `Ladezustand.Leer` haengt an der UNGEFILTERTEN Liste, die Tabelle bekommt
    /// die gefilterte - und `Tabelle.KeineTreffer` verlangt `Items.Count > 0`. Bei einer
    /// Kategorie ohne Dateien griff also kein Zweig: Kopfzeile, darunter nichts, im
    /// Blaetterwerk "0-0 von 0" (gemessen: der Textinhalt des `tbody` war leer). Es ist
    /// Punkt 0a des Plans, ueber den Seitenfilter zurueckgekommen.
    [Test]
    public void Eine_Kategorie_ohne_Dateien_sagt_es()
    {
        var handler = new ApiHandler { Dateien = [Anhang(31, "Marsch.mp3", null, null, kategorie: 9)] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.Find("input[name='kategoriefilter']").Input(" ");
        cut.WaitForState(() => cut.FindAll("div.mud-popover div.mud-list-item").Count >= 2);
        cut.FindAll("div.mud-popover div.mud-list-item").First(e => e.TextContent.Contains("Verträge")).Click();

        cut.WaitForState(() => cut.FindAll("tbody .fs-keine-treffer").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("tbody .fs-keine-treffer").TextContent,
                Does.Contain("Keine Dateien in dieser Kategorie."));
            // Der Leertext der SEITE gehoert hier nicht hin - es gibt ja Dateien.
            Assert.That(cut.Markup, Does.Not.Contain("Noch keine Dateien vorhanden."));
        });
    }

    /// Punkt 5 der Modulpruefung: Faellt die Hauptliste aus, zeigt die Seite ohnehin nur
    /// eine Fehlermeldung - die sechs Aufloeselisten liefen bis dahin trotzdem durch, im
    /// Ausfallfall womoeglich als sechs Zeitueberschreitungen, die der Benutzer abwartet.
    [Test]
    public void Faellt_die_Hauptliste_aus_laufen_die_Nebenlisten_gar_nicht_erst()
    {
        var handler = new ApiHandler { Dateien = [Anhang(31, "Anhang.pdf", "Mitglied", 41)] };
        handler.Fallen.Add("/api/dateianhaenge");

        var cut = Seite(handler);

        cut.WaitForState(() => cut.FindAll("div[role='alert']").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("div[role='alert']").TextContent,
                Does.Contain("Die Daten konnten nicht geladen werden."));
            // GENAU eine Anfrage: die gescheiterte. Keine Kategorien, keine sechs
            // Aufloeselisten hinterher.
            Assert.That(handler.Anfragen, Has.Count.EqualTo(1));
            Assert.That(handler.Anfragen[0].A, Is.EqualTo("/api/dateianhaenge"));
        });
    }

    // -- Die drei Knoepfe, an ihrer Wirkung gemessen (Befund B3/B4) -----------------------

    /// Bis zur Modulpruefung war an diesen Knoepfen nur die Anwesenheit zugesichert: Die
    /// Sabotage "«Anzeigen»/«Abspielen» auf `Herunterladen` umverdrahtet" und
    /// "«Herunterladen» ohne `OnClick`" blieben beide gruen. Die Machart ist die der
    /// Abrechnung - klicken, den Knopf DIESER Zeile, und die Wirkung an der Id festmachen.
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> DreiArten(out ApiHandler handler)
    {
        handler = new ApiHandler
        {
            Dateien =
            [
                Anhang(31, "Satzung.pdf", null, null),
                Anhang(32, "Marsch.mp3", null, null, mime: "audio/mpeg"),
                Anhang(33, "Liste.xlsx", null, null, mime: "application/vnd.ms-excel"),
            ],
        };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);
        return cut;
    }

    [Test]
    public void Der_Anzeigen_Knopf_oeffnet_die_Vorschau_des_PDF_dieser_Zeile()
    {
        var cut = DreiArten(out var handler);

        cut.FindAll("tbody tr")[0].QuerySelector("button.fs-anzeigen")!.Click();

        cut.WaitForState(() => cut.FindAll("iframe").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("iframe").GetAttribute("src"), Is.EqualTo("blob:http://x/5"));
            // Die Id DIESER Zeile - nicht die 32 oder 33 daneben.
            Assert.That(handler.Anfragen.Last(x => x.A.Contains("download")).A,
                Is.EqualTo("/api/dateianhaenge/31/download"));
            Assert.That(JSInterop.Invocations.Count(i => i.Identifier == "speichere"), Is.Zero);
        });
    }

    [Test]
    public void Der_Abspielen_Knopf_oeffnet_den_Abspieler_der_Tondatei_dieser_Zeile()
    {
        var cut = DreiArten(out var handler);

        cut.FindAll("tbody tr")[1].QuerySelector("button.fs-abspielen")!.Click();

        cut.WaitForState(() => cut.FindAll("audio").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("audio").GetAttribute("src"), Is.EqualTo("blob:http://x/5"));
            Assert.That(handler.Anfragen.Last(x => x.A.Contains("download")).A,
                Is.EqualTo("/api/dateianhaenge/32/download"));
            Assert.That(cut.FindAll("iframe"), Is.Empty);
            Assert.That(JSInterop.Invocations.Count(i => i.Identifier == "speichere"), Is.Zero);
        });
    }

    /// Und die drei Argumente von `speichere`: Dateiname, Inhalt (base64 von [1, 2, 3] =
    /// "AQID"), MIME-Typ. Ohne sie blieb `speichere("falsch.bin", [], "x/y")` unbemerkt.
    [Test]
    public void Der_Herunterladen_Knopf_laedt_die_Datei_dieser_Zeile_herunter()
    {
        var cut = DreiArten(out var handler);

        cut.FindAll("tbody tr")[2].QuerySelectorAll("button")
            .First(b => b.TextContent.Contains("Herunterladen")).Click();

        cut.WaitForState(() => JSInterop.Invocations.Any(i => i.Identifier == "speichere"));
        var speichere = JSInterop.Invocations.Single(i => i.Identifier == "speichere");
        Assert.Multiple(() =>
        {
            Assert.That(handler.Anfragen.Last(x => x.A.Contains("download")).A,
                Is.EqualTo("/api/dateianhaenge/33/download"));
            Assert.That(speichere.Arguments[0], Is.EqualTo("Liste.xlsx"));
            Assert.That(speichere.Arguments[1], Is.EqualTo("AQID"));
            Assert.That(speichere.Arguments[2], Is.EqualTo("application/vnd.ms-excel"));
            Assert.That(cut.FindAll("iframe"), Is.Empty);
        });
    }

    [Test]
    public void Die_Seite_bietet_keinen_Druckknopf_an()
    {
        var handler = new ApiHandler { Dateien = [Anhang(31, "Satzung.pdf", null, null)] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        // Abwesenheitszusicherung (Regel 7) - Sabotage in Schritt 6. Die Vorlage setzt
        // keinen druckTitel, und eine gedruckte Liste aller 1139 Notendateien waere kein
        // Dokument, sondern ein Papierstapel.
        Assert.That(cut.FindAll("button").Any(b => b.TextContent.Contains("Drucken")), Is.False);
    }
    // -- Der Kategoriefilter ueberlebt den Ausflug ins Formular (Nutzer am 2026-09-20:
    //    "Bei einem Edit-Vorgang merkt er sich nicht die ausgewaehlte Kategorie").
    //
    //    Dieselbe Mechanik wie die Vorauswahl auf /mitglieder: Die `Tabelle` merkt den Wert
    //    als Zeichenkette im Listenstand, DEUTEN muss ihn die Seite. Deshalb haengen hier
    //    ZWEI Zusicherungen - eine fuer den Hinweg (die Wahl wird geschrieben) und eine fuer
    //    den Rueckweg (der geschriebene Wert grenzt die Liste wieder ein). Eine allein
    //    bliebe gruen, wenn die jeweils andere Richtung fehlte.

    /// Die Wahl im Kategoriefeld landet im Listenstand - sonst waere sie beim Ruecksprung weg.
    [Test]
    public void Die_gewaehlte_Kategorie_wird_gemerkt()
    {
        var speicher = new ListenstandspeicherFake();
        Services.AddSingleton<IListenstandspeicher>(speicher);
        var handler = new ApiHandler
        {
            Dateien = [Anhang(31, "Satzung.pdf", null, null, kategorie: 9),
                       Anhang(32, "Vertrag.pdf", null, null, kategorie: 12)],
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        KategorieWaehlen(cut, 12);

        cut.WaitForAssertion(() =>
            Assert.That(speicher.Lade("dateien").Result.Vorauswahl, Is.EqualTo("12")));
    }

    /// Und der Rueckweg: Wer mit gesetztem Filter in eine Datei ging, findet ihn wieder.
    [Test]
    public void Die_gemerkte_Kategorie_grenzt_die_Liste_beim_Wiederkommen_ein()
    {
        var speicher = new ListenstandspeicherFake();
        speicher.Setze("dateien", new Listenstand(Vorauswahl: "12"));
        Services.AddSingleton<IListenstandspeicher>(speicher);
        var handler = new ApiHandler
        {
            Dateien = [Anhang(31, "Satzung.pdf", null, null, kategorie: 9),
                       Anhang(32, "Vertrag.pdf", null, null, kategorie: 12)],
        };

        var cut = Seite(handler);

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("Vertrag.pdf"));
    }

    /// Ein Rest aus einer frueheren Fassung darf die Liste nicht umreissen: Aus einem
    /// unlesbaren Wert wird "alle Kategorien", kein Absturz und keine leere Liste.
    ///
    /// Die ZWEITE Form ist die haeufigere und die gefaehrlichere: eine Zahl, die sich lesen
    /// laesst, zu der es aber keine Kategorie mehr gibt. Sie besteht `int.TryParse` und
    /// filterte ohne die Existenzpruefung stumm den ganzen Bestand weg - der Benutzer saehe
    /// eine leere Liste und keinen Grund dafuer.
    [TestCase("kaese")]
    [TestCase("999")]
    public void Ein_unbrauchbarer_gemerkter_Wert_zeigt_wieder_alle_Dateien(string gemerkt)
    {
        var speicher = new ListenstandspeicherFake();
        speicher.Setze("dateien", new Listenstand(Vorauswahl: gemerkt));
        Services.AddSingleton<IListenstandspeicher>(speicher);
        var handler = new ApiHandler
        {
            Dateien = [Anhang(31, "Satzung.pdf", null, null, kategorie: 9),
                       Anhang(32, "Vertrag.pdf", null, null, kategorie: 12)],
        };

        var cut = Seite(handler);

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(2)));
    }

    /// Meldet der Seite die Wahl einer Kategorie - so, wie das Auswahlfeld es tut.
    /// `0` steht wie ueberall fuer "alle" und kommt als `null` an.
    private static void KategorieWaehlen(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut, int? id)
    {
        var feld = cut.FindComponents<Fortissimo.Web.Bausteine.Auswahlfeld>()
            .Single(f => f.Instance.Name == "kategoriefilter");
        cut.InvokeAsync(() => feld.Instance.WertChanged.InvokeAsync(id)).Wait();
    }

    // -- Mehrfachauswahl und Sammelaktionen (Nutzer am 2026-09-20) --------------------
    //
    // Geprueft wird, WAS die Seite dem Server sagt und WAS sie danach tut - nicht, wie die
    // Leiste aussieht (Vorgabe "Oberflaechentests pruefen Daten und Verhalten"). Die drei
    // Knoepfe haengen an eigenen Klassen (`fs-sammel-…`), damit ein Test nicht ueber die
    // Aufschrift sucht und dabei den gleichnamigen Knopf in der ZEILE trifft.

    /// Ohne Markierung gibt es die Sammelaktionen nicht - sie erscheinen mit dem ersten
    /// Haken. Abwesenheitszusicherung: Drei dauerhaft sichtbare, gesperrte Knoepfe waeren
    /// die schlechtere Loesung, und dieser Test haelt die Entscheidung fest.
    [Test]
    public void Ohne_Markierung_stehen_keine_Sammelaktionen_in_der_Leiste()
    {
        var handler = new ApiHandler { Dateien = [Anhang(31, "Satzung.pdf", null, null)] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("button.fs-sammel-kategorie"), Is.Empty);
            Assert.That(cut.FindAll("button.fs-sammel-loeschen"), Is.Empty);
            Assert.That(cut.FindAll("button.fs-sammel-herunterladen"), Is.Empty);
        });
    }

    [Test]
    public void Mit_Markierung_erscheinen_die_drei_Sammelaktionen_und_die_Zahl()
    {
        var cut = MitMarkierung(out _, 2);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("button.fs-sammel-kategorie"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("button.fs-sammel-loeschen"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("button.fs-sammel-herunterladen"), Has.Count.EqualTo(1));
            Assert.That(cut.Find(".fs-auswahlzahl").TextContent.Trim(), Is.EqualTo("2 ausgewählt"));
        });
    }

    /// Die Kategorie geht als EIN Aufruf hinaus, mit den Ids der markierten Zeilen - nicht
    /// als zwei einzelne PATCHes, und nicht mit den Ids der ganzen Liste.
    [Test]
    public void Der_Sammelwechsel_schickt_einen_Aufruf_mit_den_markierten_Ids()
    {
        var cut = MitMarkierung(out var handler, 2);

        cut.Find("button.fs-sammel-kategorie").Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);
        KategorieImDialogWaehlen(cut, 12);
        cut.Find("form.fs-sammelwahl button[type=submit]").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.A.EndsWith("/dateianhaenge/kategorie")));
        Assert.Multiple(() =>
        {
            var aufruf = handler.Anfragen.Single(x => x.A.EndsWith("/dateianhaenge/kategorie"));
            Assert.That(aufruf.V, Is.EqualTo(HttpMethod.Patch));
            Assert.That(aufruf.A, Is.EqualTo("/api/dateianhaenge/kategorie"));
            Assert.That(handler.Rumpf, Does.Contain("\"ids\":[31,32]").IgnoreCase);
            Assert.That(handler.Rumpf, Does.Contain("12"));
            // Die dritte Zeile war nicht markiert und darf auch nicht mitgehen.
            Assert.That(handler.Rumpf, Does.Not.Contain("33"));
        });
    }

    /// Und danach: Die Liste wird neu geholt, die Markierung ist weg. Bliebe sie stehen,
    /// zeigte sie auf Zeilen, die der Benutzer nach dem Umsortieren womoeglich gar nicht
    /// mehr sieht.
    [Test]
    public void Nach_dem_Sammelwechsel_ist_die_Markierung_aufgehoben()
    {
        var cut = MitMarkierung(out var handler, 2);
        var vorher = handler.Anfragen.Count(x => x.A == "/api/dateianhaenge");

        cut.Find("button.fs-sammel-kategorie").Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);
        KategorieImDialogWaehlen(cut, 12);
        cut.Find("form.fs-sammelwahl button[type=submit]").Click();

        cut.WaitForState(() => handler.Anfragen.Count(x => x.A == "/api/dateianhaenge") == vorher + 1);
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("button.fs-sammel-kategorie"), Is.Empty));
    }

    /// Das Sammellöschen geht ueber den Sammelendpunkt - EIN Aufruf, nicht n DELETEs.
    [Test]
    public void Das_Sammelloeschen_schickt_einen_Aufruf_mit_den_markierten_Ids()
    {
        var cut = MitMarkierung(out var handler, 2);

        cut.Find("button.fs-sammel-loeschen").Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);
        Assert.That(cut.Find("div.mud-dialog").TextContent, Does.Contain("2 Dateien"));
        cut.FindAll("div.mud-dialog button").First(b => b.TextContent.Contains("Löschen")).Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.A.EndsWith("/dateianhaenge/loeschen")));
        Assert.Multiple(() =>
        {
            var aufruf = handler.Anfragen.Single(x => x.A.EndsWith("/dateianhaenge/loeschen"));
            Assert.That(aufruf.V, Is.EqualTo(HttpMethod.Post));
            Assert.That(aufruf.A, Is.EqualTo("/api/dateianhaenge/loeschen"));
            Assert.That(handler.Rumpf, Does.Contain("\"ids\":[31,32]").IgnoreCase);
            // Kein einzelnes DELETE nebenher - genau das soll der Sammelendpunkt ersparen.
            Assert.That(handler.Anfragen.Any(x => x.V == HttpMethod.Delete), Is.False);
        });
    }

    /// Das Sammel-Herunterladen holt jede markierte Datei EINZELN - es gibt kein Paket.
    /// Unter der Rueckfragegrenze laeuft es ohne Rueckfrage durch.
    [Test]
    public void Das_Sammel_Herunterladen_speichert_jede_markierte_Datei()
    {
        var cut = MitMarkierung(out var handler, 2);

        cut.Find("button.fs-sammel-herunterladen").Click();

        cut.WaitForState(() => JSInterop.Invocations.Count(i => i.Identifier == "speichere") == 2);
        Assert.Multiple(() =>
        {
            Assert.That(handler.Anfragen.Any(x => x.A == "/api/dateianhaenge/31/download"), Is.True);
            Assert.That(handler.Anfragen.Any(x => x.A == "/api/dateianhaenge/32/download"), Is.True);
            // Die unmarkierte dritte Datei bleibt liegen.
            Assert.That(handler.Anfragen.Any(x => x.A == "/api/dateianhaenge/33/download"), Is.False);
        });
    }

    /// Baut die Seite mit drei Dateien auf und markiert die ersten `anzahl` davon - ueber
    /// den Rueckruf der Tabelle, so wie MudTable ihn bei einem Klick aufs Kaestchen
    /// ausloest. Ein Klick auf das Kaestchen selbst waere ein Test ueber MudBlazors Markup.
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> MitMarkierung(out ApiHandler handler, int anzahl)
    {
        var h = new ApiHandler
        {
            Dateien =
            [
                Anhang(31, "Eins.pdf", null, null),
                Anhang(32, "Zwei.pdf", null, null),
                Anhang(33, "Drei.pdf", null, null),
            ],
        };
        handler = h;
        var cut = Seite(h);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 3);

        var tabelle = cut.FindComponent<Tabelle<DateianhangDto>>();
        cut.InvokeAsync(() => tabelle.Instance.AuswahlChanged.InvokeAsync(
            [.. h.Dateien.Take(anzahl)])).Wait();
        cut.WaitForState(() => cut.FindAll("button.fs-sammel-kategorie").Count == 1);
        return cut;
    }

    private static void KategorieImDialogWaehlen(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut, int id)
    {
        var feld = cut.FindComponents<Fortissimo.Web.Bausteine.Auswahlfeld>()
            .Single(f => f.Instance.Name == "sammelwahl");
        cut.InvokeAsync(() => feld.Instance.WertChanged.InvokeAsync(id)).Wait();
    }
}
