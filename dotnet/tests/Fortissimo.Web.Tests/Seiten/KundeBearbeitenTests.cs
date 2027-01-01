using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Kunden;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Seiten.Verwaltung;
using Fortissimo.Web.Tests.Bausteine;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class KundeBearbeitenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public KundeDto Einer { get; set; } = Kunde();
        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];

        /// Gesetzt heisst: Die Antwort auf den einzelnen Kunden kommt erst nach einem
        /// Schlag, nicht synchron. Ohne das kommt OnParametersSetAsync mit einer bereits
        /// abgeschlossenen Aufgabe zurueck, die Seite rendert nie mit `laeuft = true`, die
        /// Reiterleiste verlaesst den Renderbaum nie - und ein Test ueber den gemerkten
        /// Reiter waere in beide Richtungen gruen. Jeder Handler dieser Testreihe antwortet
        /// sonst sofort; damit ist jeder Zwischenzustand grundsaetzlich unbeobachtbar.
        public bool Langsam { get; set; }

        /// <summary>Gets or sets a value indicating whether the single customer is missing.</summary>
        public bool Fehlt { get; set; }

        /// <summary>Gets or sets the answer of the deletion preview.</summary>
        public KundeLoeschVorschauDto Vorschau { get; set; } = new(true, [], 0, 0, 0, 0, 0, 0, 0);


        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (pfad.Contains("/stammdaten/"))
                return Antwort(new List<StammdatenWertDto> { new(61, 9, "Dokument", 10, true) });
            if (pfad.Contains("dateianhaenge")) return Antwort(new List<DateianhangDto>());
            if (pfad.Contains("/statistik/")) return Antwort(Bilanz);
            if (anfrage.Method == HttpMethod.Delete) return new HttpResponseMessage(HttpStatusCode.NoContent);
            if (pfad.EndsWith("/loeschvorschau")) return Antwort(Vorschau);
            if (pfad.EndsWith("kunden")) return Antwort(new List<KundeDto> { Einer });
            if (Fehlt) return new HttpResponseMessage(HttpStatusCode.NotFound)
                { Content = new StringContent("""{"statusCode":404,"message":"Kunde 13 existiert nicht"}""") };
            if (Langsam) await Task.Yield();
            return Antwort(Einer);
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    /// Fixture-Regel (Punkt (a) aus 4b): Jedes Feld traegt einen Wert, den ein leeres
    /// Formular nicht haette - kein null, kein "", keine 0. Status ist KUNDE, nicht der
    /// erste Enum-Wert ERSTANFRAGE; sonst wuerde ein ausgefallenes Vorbelegen des
    /// Statusfelds nicht auffallen.
    private static KundeDto Kunde() =>
        new(12, 900L, "Schützenverein Nord", KundeStatus.KUNDE, "Frau Dahlke", "Deichweg 3", "28199",
            "Bremen", "0421 123456", "kontakt@sv-nord.example", "Festplatz", "14:00", "Vereinsheim",
            "13:15", "Einmarsch, drei Stücke, Ausmarsch", 180, 45,
            new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc));

    /// Die Auswertung des Statistik-Reiters. Die Zahlen sind bewusst andere als die der
    /// KundeStatistikTests-Fixture: Hier geht es darum, dass die Seite ihren Unterbereich
    /// ueberhaupt mit IHRER Kundennummer beschickt.
    private static readonly Fortissimo.Shared.Statistik.KundeAuftrittsStatistikDto Bilanz =
        new(7, 5, 2, 123450, "2019-05-04T00:00:00.000Z", "2026-06-20T00:00:00.000Z",
            [new(2025, 3, 60000)], [new("Auftritt", 4)]);

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(int id = 12) =>
        Render(b =>
        {
            b.OpenComponent<MudPopoverProvider>(0);
            b.CloseComponent();
            b.OpenComponent<MudDialogProvider>(1);
            b.CloseComponent();
            b.OpenComponent<KundeBearbeiten>(2);
            b.AddAttribute(3, nameof(KundeBearbeiten.Id), id);
            b.CloseComponent();
        });

    [Test]
    public void Der_Name_steht_als_Ueberschrift()
    {
        var cut = Seite();

        cut.WaitForState(() => cut.Find("h1").TextContent.Contains("Schützenverein"));
        Assert.That(cut.Find("h1").TextContent.Trim(), Is.EqualTo("Schützenverein Nord"));
    }

    /// Muster C: Jeder Reiter fuehrt in ein gefuelltes tabpanel - ein leeres waere fuer ein
    /// Vorleseprogramm eine Sackgasse. Und nur das aktive Panel steht im DOM, die uebrigen
    /// Unterbereiche laden also erst bei Aktivierung, ohne eigenes @if.
    [Test]
    public void Nur_der_aktive_Reiter_steht_im_DOM_und_sein_Panel_ist_gefuellt()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1);

        Assert.That(cut.FindAll("[role=tab]"), Has.Count.EqualTo(3));
        Assert.That(cut.FindAll("form.fs-kunde"), Has.Count.EqualTo(1));

        // Ueber ALLE drei Reiter, nicht nur ueber den aktiven: Die fruehere Fassung fand
        // immer nur das eine Panel im DOM, und das war beim Start Stammdaten - ein
        // inhaltsleerer Statistik-Reiter blieb damit unbemerkt (Befund B3, Sabotage a:
        // 319 gruen). Genau die Sackgasse, die Muster C ausschliesst.
        // WaitForState und nicht WaitForAssertion: NUnit merkt sich eine fehlgeschlagene
        // Zusicherung auch dann, wenn bUnit sie abfaengt und die Pruefung wiederholt.
        for (var reiter = 0; reiter < 3; reiter++)
        {
            var nummer = reiter;
            cut.FindAll("[role=tab]")[nummer].Click();
            cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1
                                   && cut.Find("[role=tabpanel]").TextContent.Trim().Length > 0);
            Assert.That(cut.Find("[role=tabpanel]").TextContent.Trim(), Is.Not.Empty,
                $"Reiter {nummer} fuehrt in ein leeres Panel.");
            Assert.That(cut.FindAll("[role=tabpanel]"), Has.Count.EqualTo(1));
        }

        cut.FindAll("[role=tab]")[0].Click();
        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);

        // Seit Teilplan 4c, Aufgabe 4 steht die Statistik zwischen Stammdaten und Dateien -
        // der Dateien-Reiter ist damit der dritte (Index 2).
        cut.FindAll("[role=tab]")[2].Click();

        cut.WaitForState(() => cut.FindAll("input[type=file]").Count == 1);
        Assert.That(cut.FindAll("form.fs-kunde"), Is.Empty,
            "Der Stammdaten-Reiter darf nicht im Hintergrund weiterleben.");
    }

    /// Die Dateien werden erst beim Oeffnen ihres Reiters geholt - das ist der ganze Zweck
    /// von "weitere Reiter laden ihre Unterkomponenten erst bei Aktivierung".
    [Test]
    public void Die_Dateien_werden_erst_beim_Oeffnen_ihres_Reiters_geladen()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1);
        Assert.That(handler.Anfragen.Any(a => a.A.Contains("dateianhaenge")), Is.False);

        cut.FindAll("[role=tab]")[2].Click();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.A.Contains("dateianhaenge")));
        Assert.That(handler.Anfragen.Last(a => a.A.Contains("dateianhaenge")).A,
            Is.EqualTo("/api/dateianhaenge?entityType=Kunde&entityId=12"));
    }

    /// Gegenstueck zum Dateien-Test, und der zweite Teil von Befund B3: Die Auswertung lief
    /// bis hierher unter keiner Zusicherung. `KundeStatistik` zusaetzlich VOR die Reiter zu
    /// ziehen - die Auswertung laedt dann eifrig beim Seitenaufruf mit - liess 319 von 319
    /// Tests gruen. Mitgeprueft ist die Verdrahtung KundeId="@Id": ein fest verdrahtetes
    /// KundeId="1" faellt an der Adresse auf.
    [Test]
    public void Die_Statistik_wird_erst_beim_Oeffnen_ihres_Reiters_geladen()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1);
        Assert.That(handler.Anfragen.Any(a => a.A.Contains("statistik/")), Is.False,
            "Vor dem Klick darf keine Auswertung angefordert worden sein.");

        cut.FindAll("[role=tab]")[1].Click();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.A.Contains("statistik/")));
        Assert.That(handler.Anfragen.Where(a => a.A.Contains("statistik/")).Select(a => a.A),
            Is.EqualTo(new[] { "/api/statistik/kunde/12" }));
        // Und der Reiter zeigt die Auswertung wirklich an, nicht nur ein leeres Panel.
        cut.WaitForAssertion(() => Assert.That(
            cut.Find("div[data-kennzahl='Termine gesamt'] div.fs-kennzahl-wert").TextContent.Trim(),
            Is.EqualTo("7")));
    }

    /// Vom Pruefer gefunden, in keinem Bericht erwaehnt: Beim Blaettern zum naechsten Kunden
    /// sprang die Seite auf Reiter 0 zurueck - `laeuft = true` nimmt in
    /// OnParametersSetAsync die ganze Reiterleiste kurz aus dem Renderbaum, und die Leiste
    /// kaeme danach neu bei Stammdaten heraus. Die Vorlage behaelt den Reiter (useState, die
    /// Komponente wird nicht neu montiert). Entschieden: den Reiter behalten - jetzt,
    /// solange es zwei sind; mit Aufgabe 6 werden es fuenf.
    [Test]
    public void Beim_Blaettern_bleibt_der_gewaehlte_Reiter_stehen()
    {
        // Ohne MudPopoverProvider/MudDialogProvider: Dieser Test braucht beide nicht, und
        // nur als eigene Wurzel laesst sich die Komponente mit einem neuen Routenparameter
        // erneut rendern - genau das, was ein Klick auf "nächster Eintrag" tut (derselbe
        // Komponentenbaum, neue Id; kein neues Montieren).
        var cut = Render<KundeBearbeiten>(p => p.Add(s => s.Id, 12));
        cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1);
        cut.FindAll("[role=tab]")[1].Click();
        cut.WaitForState(() => handler.Anfragen.Any(a => a.A.Contains("statistik/")));

        handler.Langsam = true;
        cut.Render(p => p.Add(s => s.Id, 40));

        // WaitForState und nicht WaitForAssertion: NUnit merkt sich eine fehlgeschlagene
        // Zusicherung auch dann, wenn bUnit sie abfaengt und die Pruefung wiederholt - der
        // Test waere sonst rot, obwohl der erwartete Zustand einen Rendervorgang spaeter da
        // ist. Ein Praedikat traegt diesen Nebeneffekt nicht.
        cut.WaitForState(() => cut.FindAll("[role=tabpanel]").Count == 1
                               && handler.Anfragen.Any(a => a.A == "/api/statistik/kunde/40"));

        Assert.That(cut.Find("[role=tab][aria-selected=true]").TextContent.Trim(), Is.EqualTo("Statistik"),
            "Wer im Statistik-Reiter blaettert, soll dort bleiben.");
        Assert.That(cut.Find("div[data-kennzahl='Termine gesamt'] div.fs-kennzahl-wert").TextContent.Trim(),
            Is.EqualTo("7"), "Und die Auswertung des neuen Kunden steht auch wirklich da.");
    }

    [Test]
    public void Das_Formular_ist_vorbelegt()
    {
        var cut = Seite();

        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);
        Assert.That(cut.Find("input[name=name]").GetAttribute("value"), Is.EqualTo("Schützenverein Nord"));
        Assert.That(cut.Find("input[name=ansprechpartner]").GetAttribute("value"), Is.EqualTo("Frau Dahlke"));
        Assert.That(cut.Find("input[name=standard-auftrittsort]").GetAttribute("value"), Is.EqualTo("Festplatz"));
        Assert.That(cut.Find("input[name=standard-dauer-gesamt]").GetAttribute("value"), Is.EqualTo("180"));
    }

    /// Der Kern der Fixture-Regel: Die Does.Not.Contain-Zeilen treffen Felder, die die
    /// Fixture GESETZT hat. Faellt das Vorbelegen aus, gehen sie als null mit - und der
    /// Test wird rot.
    [Test]
    public void Nur_das_geaenderte_Feld_geht_hinaus()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);

        cut.Find("input[name=ort]").Change("Delmenhorst");
        cut.Find("form.fs-kunde").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        var patch = handler.Anfragen.Last(a => a.V == HttpMethod.Patch);
        Assert.That(patch.A, Is.EqualTo("/api/kunden/12"));
        Assert.That(patch.R, Does.Contain("\"ort\":\"Delmenhorst\""));
        Assert.That(patch.R, Does.Not.Contain("name"), "Der unveraenderte Name darf nicht mitgehen.");
        Assert.That(patch.R, Does.Not.Contain("status"), "Der unveraenderte Status darf nicht mitgehen.");
        Assert.That(patch.R, Does.Not.Contain("ansprechpartner"));
        Assert.That(patch.R, Does.Not.Contain("standardAuftrittsort"));
        Assert.That(patch.R, Does.Not.Contain("standardDauerGesamtMinuten"));
        Assert.That(patch.R, Does.Not.Contain("standardAblaufplan"));
    }

    /// Befund B5 der Nachpruefung des Mitgliedermoduls, dort als Muster des ganzen
    /// Teilplans erkannt: Alle drei Bearbeiten-Testklassen pruefen den Rumpf des PATCH und
    /// danach nichts mehr. Ein Speichern, das den Benutzer wortlos stehen laesst,
    /// traf keinen Test. Seit dem 2026-09-19 SOLL es stehen lassen - aber nicht wortlos.
    [Test]
    public void Nach_dem_Speichern_meldet_es_sich_und_bleibt_stehen()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);

        cut.Find("input[name=telefon]").Change("0421 999");
        cut.Find("form.fs-kunde").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        Assert.Multiple(() =>
        {
            Assert.That(snackbar.ShownSnackbars.Select(s => s.Message?.ToString()),
                Has.Some.EqualTo("Kunde gespeichert."));
            // **Kein Sprung in die Liste** (Nutzer am 2026-09-19: "das Speichern sollte
                // einen nicht direkt dorthin zurueckfuehren"). Wer weiterarbeiten will,
                // bleibt stehen; zurueck fuehrt der Pfeil oben im Formular.
                Assert.That(Services.GetRequiredService<NavigationManager>().Uri,
                    Does.Not.EndWith("/kunden"));
        });
    }

    [Test]
    public void Ein_geleertes_Feld_geht_als_ausdrueckliches_null_hinaus()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);

        cut.Find("input[name=telefon]").Change("");
        cut.Find("form.fs-kunde").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        Assert.That(handler.Anfragen.Last(a => a.V == HttpMethod.Patch).R, Does.Contain("\"telefon\":null"));
    }

    /// Der Status ist ein Enum und wird als Enum-Name verschickt, nicht als Zahl und nicht
    /// als deutsche Beschriftung - JsonVertrag hat den Wandler dafuer.
    [Test]
    public void Der_geaenderte_Status_geht_als_Enum_Name_hinaus()
    {
        // Kein eigenes Render<MudPopoverProvider>() wie in den Bausteintests: `Seite()`
        // rendert bereits einen mit, und ein zweiter im selben Kontext wirft
        // "There is already a subscriber to the content with the given section ID
        // 'mud-overlay-to-popover-provider'". Die Klappliste steht deshalb in `cut`.
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);

        cut.Find("input[name=status]").Input("Erst");
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);
        cut.FindAll("div.mud-list-item").First().Click();
        // Warten, bis die Klappliste wieder zu ist: Der Klick stoesst zwei Rendervorgaenge
        // an, und dabei bekommen die nachfolgenden Elemente neue Ereignis-Ids. Wer gleich
        // danach das Formular abschickt, greift gelegentlich die alte ab - bUnit meldet
        // dann `UnknownEventHandlerIdException`. Dieselbe Wartezeile wie in
        // `TerminZusagenTests` und `NachrichtVerfassenTests`; nur eine Warte-, keine
        // Pruefzeile (Befund K-8 der Modulpruefung Kommunikation).
        cut.WaitForState(() => cut.FindAll("div.mud-popover-open").Count == 0);
        cut.Find("form.fs-kunde").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        Assert.That(handler.Anfragen.Last(a => a.V == HttpMethod.Patch).R,
            Does.Contain("\"status\":\"ERSTANFRAGE\""));
    }

    /// Eine unbrauchbare Dauer wird gemeldet, nicht stillschweigend als null verschickt -
    /// sonst loeschte ein Tippfehler die Vorbelegung.
    [Test]
    public void Eine_unsinnige_Dauer_wird_gemeldet_statt_verschickt()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);

        cut.Find("input[name=standard-dauer-gesamt]").Change("drei Stunden");
        cut.Find("form.fs-kunde").Submit();

        cut.WaitForState(() => cut.Markup.Contains("Die Dauer muss eine Zahl ab 0 Minuten sein."));
        Assert.That(handler.Anfragen.Any(a => a.V == HttpMethod.Patch), Is.False);
    }

    /// Entschiedener Punkt 8 des Teilplans, hier wie bei MusikstueckBearbeitenTests:
    /// `Required="true"` zeichnet nur den Stern - ohne MudForm und ohne Validator laesst
    /// EditForm jedes Submit durch. Der leere Pflichtname sperrt deshalb den Knopf.
    /// Die Zaehlung am Ende statt einer Zusicherung gleich nach dem ersten Submit: ein
    /// faelschlich abgeschicktes PATCH liefe asynchron und waere gleich danach womoeglich
    /// noch gar nicht angekommen.
    [Test]
    public void Ein_geleerter_Name_sperrt_das_Speichern()
    {
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll("form.fs-kunde").Count == 1);
        Assert.That(cut.Find("form.fs-kunde button[type=submit]").HasAttribute("disabled"), Is.False,
            "Mit gefuelltem Namen ist der Knopf klickbar.");

        cut.Find("input[name=name]").Change("   ");

        cut.WaitForState(() => cut.Find("form.fs-kunde button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.fs-kunde").Submit();

        // Ohne Umlaut: JsonVertrag schreibt "Sch\u00FCtzenverein", ein Does.Contain
        // auf den Umlaut traefe nie.
        cut.Find("input[name=name]").Change("Buergerverein Nord");

        cut.WaitForState(() => !cut.Find("form.fs-kunde button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.fs-kunde").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Patch));
        Assert.Multiple(() =>
        {
            Assert.That(handler.Anfragen.Count(a => a.V == HttpMethod.Patch), Is.EqualTo(1),
                "Der Versuch bei gesperrtem Knopf darf nichts verschickt haben.");
            Assert.That(handler.Anfragen.Last(a => a.V == HttpMethod.Patch).R,
                Does.Contain("\"name\":\"Buergerverein Nord\""));
        });
    }

    /// Ohne gemerkte Liste blaettert der Baustein ueber die API - bei einem einzigen Kunden
    /// gibt es dann weder Vorgaenger noch Nachfolger, aber die Stellenangabe steht da.
    [Test]
    public void Das_Blaettern_faellt_auf_die_API_zurueck()
    {
        var cut = Seite();

        cut.WaitForState(() => cut.Markup.Contains("1 / 1"));
        Assert.That(cut.FindAll("a[aria-label='Nächster Eintrag']"), Is.Empty);
    }

    /// Mit gemerkter Liste blaettert er darin - und fragt die API gar nicht erst.
    [Test]
    public void Mit_gemerkter_Liste_blaettert_er_darin()
    {
        var speicher = new ReihenfolgespeicherFake();
        speicher.Stand["kunden"] = [5, 12, 40];
        Services.AddSingleton<IReihenfolgespeicher>(speicher);

        var cut = Seite();

        cut.WaitForState(() => cut.Markup.Contains("2 / 3"));
        Assert.That(cut.Find("a[aria-label='Vorheriger Eintrag']").GetAttribute("href"),
            Is.EqualTo("/kunden/5/bearbeiten"));
        Assert.That(cut.Find("a[aria-label='Nächster Eintrag']").GetAttribute("href"),
            Is.EqualTo("/kunden/40/bearbeiten"));
    }

    /// <summary>Open appointments block the deletion: they are listed with links and nothing is deleted.</summary>
    [Test]
    public void Offene_Termine_werden_genannt_statt_zu_loeschen()
    {
        handler.Vorschau = new(false,
            [new(5, "Stadtfest", new DateTime(2027, 5, 1), TerminStatus.BESTAETIGT)], 0, 0, 0, 0, 0, 0, 0);
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll(".fs-kunde-loeschen").Count == 1);

        cut.Find(".fs-kunde-loeschen").Click();

        cut.WaitForState(() => cut.FindAll("a[href='/termine/5/bearbeiten']").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("a[href='/termine/5/bearbeiten']").TextContent, Does.Contain("Stadtfest"));
            Assert.That(cut.FindAll(".mud-dialog"), Is.Empty);
            Assert.That(handler.Anfragen.Any(a => a.V == HttpMethod.Delete), Is.False);
        });
    }

    /// <summary>The question names what happens; confirming deletes and returns to the list.</summary>
    [Test]
    public void Loeschen_fragt_nach_und_fuehrt_zur_Liste()
    {
        handler.Vorschau = new(true, [], 2, 1, 0, 1, 1, 3, 1);
        var cut = Seite();
        cut.WaitForState(() => cut.FindAll(".fs-kunde-loeschen").Count == 1);

        cut.Find(".fs-kunde-loeschen").Click();
        cut.WaitForState(() => cut.FindAll(".mud-dialog").Count == 1);
        var frage = cut.Find(".mud-dialog").TextContent;
        cut.FindAll(".mud-dialog button").Single(b => b.TextContent.Contains("Kunde löschen")).Click();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Delete && a.A.EndsWith("kunden/12")));
        cut.WaitForState(() => Services.GetRequiredService<NavigationManager>().Uri.EndsWith("/kunden"));
        Assert.Multiple(() =>
        {
            Assert.That(frage, Does.Contain("3 Termine behalten den Namen"));
            Assert.That(frage, Does.Contain("3 Dateien"));
            Assert.That(frage, Does.Contain("1 durchgeführter Termin mit Preis hat keine Rechnung"));
        });
    }

    /// <summary>A customer that fails to load leaves no delete button of the previous one.</summary>
    [Test]
    public void Nach_einem_Ladefehler_bleibt_kein_Loeschknopf_stehen()
    {
        var cut = Render<KundeBearbeiten>(p => p.Add(x => x.Id, 12));
        cut.WaitForState(() => cut.FindAll(".fs-kunde-loeschen").Count == 1);

        handler.Fehlt = true;
        cut.Render(p => p.Add(x => x.Id, 13));

        cut.WaitForState(() => cut.Markup.Contains("Kunde 13 existiert nicht"));
        Assert.That(cut.FindAll(".fs-kunde-loeschen"), Is.Empty);
    }
}
