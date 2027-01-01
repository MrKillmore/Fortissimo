using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Erinnerungen;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Zusagen;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TerminZusagenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<ZusageDto> Zusagen { get; set; } = [];
        public List<MitgliedDto> Mitglieder { get; set; } = [];
        public List<int> Anwesende { get; set; } = [];
        public GeneriereErgebnisDto Erzeugt { get; set; } = new(12, 3);
        public ErinnerungenFuerTerminDto Erinnert { get; set; } = new(new ZusageErinnerungErgebnisDto(7, 9));
        public int GeloeschtGesamt { get; set; } = 15;

        /// Gesetzt heisst: `/mitglieder` faellt aus - das Auswahlfeld "Musiker anfragen" hat
        /// dann nichts anzubieten (Befund B5 der Modulpruefung).
        public bool MitgliederFehlen { get; set; }

        public List<string> Aufrufe { get; } = [];
        public List<string> Ruempfe { get; } = [];

        /// Ein anhaltbares Laden (Regel 8 aus 4c): Ohne das ist jeder Zwischenzustand
        /// unbeobachtbar, weil der Handler sofort antwortet.
        public TaskCompletionSource? Bremse { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.PathAndQuery;
            Aufrufe.Add($"{anfrage.Method} {pfad}");
            if (anfrage.Content is not null) Ruempfe.Add(await anfrage.Content.ReadAsStringAsync(ct));
            if (Bremse is not null) await Bremse.Task;

            if (anfrage.Method == HttpMethod.Put && pfad.EndsWith("/anwesenheit"))
                return Ok(new { success = true });
            // Der EINE Loeschendpunkt mit Antwortkoerper - die Oberflaeche meldet die Zahl.
            // Ein `success` darf hier NICHT mehr stehen: `JsonVertrag` verbietet unbekannte
            // Felder, der Aufruf flaeche also. Genau so ist dieser Fake rot geworden, als
            // das NestJS-Erbe mit v3.1.31 aus dem Backend verschwand (Befund B2).
            if (anfrage.Method == HttpMethod.Delete && pfad.EndsWith("/zusagen"))
                return Ok(new { geloescht = GeloeschtGesamt });
            if (anfrage.Method == HttpMethod.Delete)
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            if (pfad.EndsWith("/zusagen/generieren"))
                return Ok(Erzeugt);
            if (pfad.Contains("/erinnerungen/termin/"))
                return Ok(Erinnert);
            if (anfrage.Method == HttpMethod.Post && pfad.EndsWith("/zusagen"))
                return Ok(new ZusageDto(199, 7, 33, "u-neu", ZusageStatus.OFFEN));
            if (anfrage.Method == HttpMethod.Patch)
                return Ok(new ZusageDto(101, 7, 31, "u-1", ZusageStatus.ABGESAGT));
            if (pfad.EndsWith("/anwesenheit"))
                return Ok(Anwesende);
            if (pfad.EndsWith("/zusagen"))
                return Ok(Zusagen);
            if (pfad.EndsWith("/mitglieder"))
                return MitgliederFehlen
                    ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                        { Content = new StringContent(
                            """{"statusCode":500,"message":"Mitgliederverzeichnis nicht erreichbar","error":"Internal Server Error"}""") }
                    : Ok(Mitglieder);

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Ok<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    private static MitgliedDto Mitglied(int id, string vorname, string nachname) =>
        new(id, null, null, vorname, nachname, null, null, null, null, null, null, null,
            2, null, null, null, null, DateTime.UnixEpoch, true, true, null, null, null, false, [], []);

    private static ApiHandler Bestand() => new()
    {
        // Drei Zusagen, drei Status - und die Namen so gewaehlt, dass die alphabetische
        // Nachsortierung innerhalb eines Status sichtbar wird (Baum vor Zimmer).
        Zusagen =
        [
            new(101, 7, 31, "u-1", ZusageStatus.ABGESAGT),
            new(102, 7, 32, "u-2", ZusageStatus.OFFEN),
            new(103, 7, 33, "u-3", ZusageStatus.ZUGESAGT),
            new(104, 7, 34, "u-4", ZusageStatus.ZUGESAGT),
        ],
        Mitglieder =
        [
            Mitglied(31, "Anna", "Ahrens"),
            Mitglied(32, "Bernd", "Baum"),
            Mitglied(33, "Zora", "Zimmer"),
            Mitglied(34, "Carla", "Baum"),
            Mitglied(35, "Dieter", "Dorn"),   // ohne Zusage - steht im Anfrage-Feld
        ],
        // **Anna Ahrens (31) hat ABGESAGT und ist trotzdem anwesend** - "auch Abgesagte
        // kommen manchmal trotzdem". Genau diese Zeile traegt die Zusicherung, dass
        // "Zugesagte abhaken" eine VEREINIGUNG bildet: Waeren nur Zugesagte vorbelegt
        // (der Bestand hatte anfangs nur die 34, die selbst zugesagt hat), lieferten
        // Vereinigung und Ersetzung dasselbe Ergebnis, und die Sabotage
        // "Anwesende = [.. zugesagte]" blieb gruen - am 2026-09-12 nachgemessen.
        //
        // **99 hat gar keine Zusage** - der Altdatenfall, den die Vorlage ausdruecklich
        // stehen laesst ("auch Anwesenheiten ohne Zusagesatz bleiben im Bestand und
        // ueberleben das naechste Speichern"). Er haelt zwei Dinge fest, die sonst kein
        // Test saehe: dass die 99 beim naechsten Speichern mitgeht, und dass der Zaehler
        // "x von y anwesend" nur die Anwesenden MIT Zusage zaehlt - sonst stuende an einem
        // Termin mit Altdaten "5 von 4 anwesend".
        Anwesende = [31, 34, 99],
    };

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Liste(ApiHandler handler)
    {
        Services.AddSingleton(ApiMit(handler));
        return Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudDialogProvider>(1);
            builder.CloseComponent();
            builder.OpenComponent<TerminZusagen>(2);
            builder.AddComponentParameter(3, nameof(TerminZusagen.TerminId), 7);
            builder.CloseComponent();
        });
    }

    /// Zusagen zuerst, dann Offene, Absagen ans Ende - innerhalb alphabetisch nach dem
    /// ANZEIGEnamen ("Carla Baum" vor "Zora Zimmer"), mit deutscher Sortierung.
    [Test]
    public void Sortiert_nach_Status_und_dann_nach_Name()
    {
        var cut = Liste(Bestand());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        var namen = cut.FindAll("td[data-label='Name']").Select(z => z.TextContent.Trim()).ToList();
        Assert.That(namen, Is.EqualTo(new[] { "Carla Baum", "Zora Zimmer", "Bernd Baum", "Anna Ahrens" }));
    }

    /// **Der Reiter laedt die Liste des AUFGERUFENEN Termins** (Befund B2 der Modulpruefung):
    /// `Api.TerminZusagen(TerminId)` und `Api.Anwesenheit(TerminId)` -> `1` blieben gruen,
    /// weil kein Test den Pfad ansah. Die Haken stuenden dann an den falschen Namen.
    /// SABOTAGE PFLICHT: in `Laden` `TerminId` durch `1` ersetzen -> dieser Test wird rot.
    [Test]
    public void Laedt_Zusagen_und_Anwesenheit_des_aufgerufenen_Termins()
    {
        var handler = Bestand();
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        Assert.That(handler.Aufrufe, Does.Contain("GET /api/termine/7/zusagen"));
        Assert.That(handler.Aufrufe, Does.Contain("GET /api/termine/7/anwesenheit"));
        Assert.That(handler.Aufrufe.Any(a => a.Contains("/termine/1/")), Is.False);
    }

    /// Angeboten werden nur Mitglieder OHNE Zusage - wer schon angefragt ist, taucht nicht
    /// ein zweites Mal auf.
    [Test]
    public void Das_Anfragefeld_bietet_nur_Mitglieder_ohne_Zusage_an()
    {
        var cut = Liste(Bestand());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        // Zwei Leerzeichen statt einer leeren Eingabe: `Input("")` aendert den Wert des
        // Feldes nicht und loest deshalb gar kein Ereignis aus; Leerraum ist fuer
        // `Auswahlfeld.Passende` dasselbe wie leer und zeigt die ganze Liste (dieselbe
        // Machart wie in MitgliedZusagenTests und ErziehungsberechtigteTests).
        cut.Find("input[name='musiker']").Input("  ");
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);

        var angeboten = cut.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim()).ToList();
        Assert.That(angeboten, Is.EqualTo(new[] { "Dieter Dorn" }));
    }

    [Test]
    public void Fragt_einen_Musiker_an()
    {
        var handler = Bestand();
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        cut.Find("input[name='musiker']").Input("Dieter");
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);
        cut.FindAll("div.mud-list-item").First().Click();
        // Warten, bis die Klappliste wieder zu ist: Der Klick stoesst zwei Rendervorgaenge
        // an (die Auswahl steht, das Auswahlfeld setzt seinen Text zurueck), und dabei
        // bekommen die nachfolgenden Elemente neue Ereignis-Ids. Wer gleich danach den
        // Anfragen-Knopf sucht, greift gelegentlich die alte ab - bUnit meldet dann
        // `UnknownEventHandlerIdException` (in sechs vollen Laeufen einmal gesehen). Nur
        // eine Warte-, keine Pruefzeile; dieselbe Loesung wie in `NachrichtVerfassenTests`.
        cut.WaitForState(() => cut.FindAll("div.mud-popover-open").Count == 0);
        cut.Find("button.fs-zusage-anfragen").Click();

        cut.WaitForState(() => handler.Aufrufe.Any(a => a.StartsWith("POST") && a.EndsWith("/termine/7/zusagen")));
        Assert.That(handler.Aufrufe, Does.Contain("POST /api/termine/7/zusagen"));
        Assert.That(handler.Ruempfe, Does.Contain("""{"mitgliedId":35}"""));
        Assert.That(Services.GetRequiredService<ISnackbar>().ShownSnackbars.Select(s => s.Message?.ToString()),
            Does.Contain("Musiker angefragt."));
    }

    /// Beide Zahlen nennen: Sonst saehen "nichts passiert" und "alle waren schon da" gleich
    /// aus (wortgleiche Begruendung wie in der Vorlage).
    [Test]
    public void Das_Erzeugen_nennt_beide_Zahlen()
    {
        var handler = Bestand();
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        cut.Find("button.fs-zusagen-spieler").Click();
        cut.WaitForState(() => Services.GetRequiredService<ISnackbar>().ShownSnackbars.Any());

        // **Der Pfad, nicht nur der Rumpf** (Befund B2): "Zusagen fuer alle erzeugen" an
        // Termin 1 statt 7 legte rund hundert Zusagen am falschen Termin an und meldete den
        // Erfolg - die teuerste der drei Wirkungen dieses Reiters.
        Assert.That(handler.Aufrufe, Does.Contain("POST /api/termine/7/zusagen/generieren"));
        Assert.That(handler.Ruempfe, Does.Contain("""{"nurSpielterminteilnehmer":true}"""));
        Assert.That(Services.GetRequiredService<ISnackbar>().ShownSnackbars.First().Message?.ToString(),
            Is.EqualTo("12 Zusagen angelegt, 3 waren bereits vorhanden."));
    }

    [Test]
    public void Ohne_neue_Zusagen_sagt_die_Meldung_das_ausdruecklich()
    {
        var handler = Bestand();
        handler.Erzeugt = new GeneriereErgebnisDto(0, 15);
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        cut.Find("button.fs-zusagen-alle").Click();
        cut.WaitForState(() => Services.GetRequiredService<ISnackbar>().ShownSnackbars.Any());

        Assert.That(handler.Aufrufe, Does.Contain("POST /api/termine/7/zusagen/generieren"));
        Assert.That(handler.Ruempfe, Does.Contain("""{"nurSpielterminteilnehmer":false}"""));
        Assert.That(Services.GetRequiredService<ISnackbar>().ShownSnackbars.First().Message?.ToString(),
            Is.EqualTo("Keine neuen Zusagen — alle 15 waren bereits vorhanden."));
    }

    [Test]
    public void Erinnert_an_die_offenen_Zusagen()
    {
        var handler = Bestand();
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        // Der Knopf nennt die Zahl der offenen Zusagen - hier genau eine.
        Assert.That(cut.Find("button.fs-zusagen-erinnern").TextContent, Does.Contain("1 offene erinnern"));

        cut.Find("button.fs-zusagen-erinnern").Click();
        cut.WaitForState(() => Services.GetRequiredService<ISnackbar>().ShownSnackbars.Any());

        Assert.That(handler.Aufrufe, Does.Contain("POST /api/erinnerungen/termin/7"));
        Assert.That(Services.GetRequiredService<ISnackbar>().ShownSnackbars.First().Message?.ToString(),
            Is.EqualTo("7 Mitglieder an ihre offene Zusage erinnert."));
    }

    /// ABWESENHEITSZUSICHERUNG - vor der Umsetzung schon gruen. SABOTAGE PFLICHT: die
    /// Bedingung `offene > 0` entfernen -> dieser Test muss rot werden.
    [Test]
    public void Ohne_offene_Zusagen_gibt_es_keinen_Erinnerungsknopf()
    {
        var handler = Bestand();
        handler.Zusagen = [new(103, 7, 33, "u-3", ZusageStatus.ZUGESAGT)];
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        Assert.That(cut.FindAll("button.fs-zusagen-erinnern"), Is.Empty);
    }

    /// "Zugesagte abhaken" setzt die Anwesenheit ALLER Zugesagten und verliert dabei keine
    /// bereits gesetzte (Vereinigungsmenge). 33 kommt dazu, 34 war schon da - und **31
    /// bleibt stehen, obwohl er abgesagt hat**: Das ist die Haelfte, die Vereinigung von
    /// Ersetzung unterscheidet. `[ArrayEindeutig]` am DTO: Keine Id darf doppelt im Rumpf
    /// stehen - deshalb der HashSet-Weg im Code.
    ///
    /// SABOTAGE PFLICHT: in `ZugesagteAbhaken` die Vereinigung durch
    /// `Anwesende = [.. zugesagte]` ersetzen -> dieser Test muss rot werden (die 31 fehlt).
    [Test]
    public void Zugesagte_abhaken_ergaenzt_die_Anwesenheit_ohne_Duplikate()
    {
        var handler = Bestand();
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        cut.Find("button.fs-zusagen-abhaken").Click();
        cut.WaitForState(() => handler.Aufrufe.Any(a => a.StartsWith("PUT")));

        // Der Pfad traegt die Id der aufgerufenen Seite (Befund B2) - sonst gingen die Haken
        // an einen fremden Termin.
        Assert.That(handler.Aufrufe, Does.Contain("PUT /api/termine/7/anwesenheit"));
        var rumpf = handler.Ruempfe.Last();
        Assert.That(rumpf, Does.Contain("31").And.Contain("33").And.Contain("34").And.Contain("99"));
        // Genau vier Ids, keine doppelte - die 34 war schon anwesend und steht nur einmal
        // da, und die 99 ohne Zusagesatz geht unveraendert wieder hinaus.
        Assert.That(System.Text.RegularExpressions.Regex.Matches(rumpf, @"\d+").Count, Is.EqualTo(4));
    }

    /// Der Knopf nennt, wie viele abgehakt werden - und der Stand daneben alle drei Zahlen.
    /// **"2 von 4" und nicht "3 von 4"**: Gezaehlt werden nur Anwesende MIT Zusage, wie in
    /// der Vorlage. Die 99 der Fixture ist anwesend, hat aber keine Zusage - ohne diese
    /// Einschraenkung stuende an einem Termin mit Altdaten "5 von 4 anwesend".
    [Test]
    public void Die_Kopfzeile_nennt_alle_Zahlen()
    {
        var cut = Liste(Bestand());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        Assert.That(cut.Find("button.fs-zusagen-abhaken").TextContent, Does.Contain("(2)"));
        Assert.That(cut.Find("p.fs-zusagen-stand").TextContent.Trim(),
            Is.EqualTo("2 zugesagt · 1 offen · 2 von 4 anwesend"));
    }

    /// **"0 offen" verschwindet nicht.** Der Erinnerungsknopf zeigt die Zahl der Offenen
    /// nur, SOLANGE sie groesser als 0 ist - genau im Augenblick des Erfolgs ("alle haben
    /// geantwortet") gaebe es ohne den Nebentext gar keine Auskunft mehr (Befund S2-5).
    /// Die Vorlage traegt ihn als Nebentext der Karte.
    [Test]
    public void Der_Stand_nennt_die_Offenen_auch_wenn_es_keine_mehr_gibt()
    {
        var handler = Bestand();
        handler.Zusagen =
        [
            new(103, 7, 33, "u-3", ZusageStatus.ZUGESAGT),
            new(104, 7, 34, "u-4", ZusageStatus.ZUGESAGT),
        ];
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        Assert.That(cut.FindAll("button.fs-zusagen-erinnern"), Is.Empty);
        Assert.That(cut.Find("p.fs-zusagen-stand").TextContent, Does.Contain("0 offen"));
    }

    /// "Läuft…" waehrend des Erinnerungslaufs - ein Knopf, der nur grau wird, laesst offen,
    /// ob ueberhaupt etwas passiert (Befund S2-6). Das anhaltbare Laden macht den
    /// Zwischenzustand erst beobachtbar (Regel 8 aus 4c).
    [Test]
    public void Der_Erinnerungsknopf_sagt_waehrenddessen_dass_er_laeuft()
    {
        var handler = Bestand();
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        handler.Bremse = new TaskCompletionSource();
        cut.Find("button.fs-zusagen-erinnern").Click();

        cut.WaitForState(() => cut.Find("button.fs-zusagen-erinnern").TextContent.Contains("Läuft"));
        Assert.That(cut.Find("button.fs-zusagen-erinnern").HasAttribute("disabled"), Is.True);

        handler.Bremse.SetResult();
        cut.WaitForState(() => cut.Find("button.fs-zusagen-erinnern").TextContent.Contains("offene erinnern"));
    }

    /// Die Zusatzspalten nach der Projektregel "alle DTO-Felder anbieten" (Befund S2-2).
    /// `Uuid` ist ausdruecklich fuer die Verwaltung da - "um den Antwort-Link von Hand
    /// herauszugeben" (Kommentar an ZusageDto).
    [Test]
    public void Die_Antwort_Kennung_laesst_sich_einblenden()
    {
        var cut = Liste(Bestand());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        Assert.That(cut.Markup, Does.Not.Contain("u-4"));

        SpalteEinblenden<ZusageDto>(cut, "Antwort-Kennung");

        Assert.That(cut.Find("td[data-label='Antwort-Kennung']").TextContent.Trim(), Is.EqualTo("u-4"));
    }

    /// Anwesenheit optimistisch setzen und bei einem Fehler zuruecknehmen. `MudCheckBox`
    /// schreibt `checked=""` bei true und laesst es bei false weg (in 4c gemessen).
    [Test]
    public void Ein_Haken_geht_sofort_hinaus()
    {
        var handler = Bestand();
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        // Zora Zimmer (33) ist noch nicht anwesend - Zeile 2 der sortierten Liste.
        var kaestchen = cut.FindAll("td[data-label='Anwesend'] input[type='checkbox']")[1];
        kaestchen.Change(true);

        cut.WaitForState(() => handler.Aufrufe.Any(a => a.StartsWith("PUT")));
        Assert.That(handler.Aufrufe, Does.Contain("PUT /api/termine/7/anwesenheit"));
        Assert.That(handler.Ruempfe.Last(), Does.Contain("33"));
    }

    /// **Die `Task.Yield`-Zusicherung.** Ohne den Punkt zwischen optimistischem Setzen und
    /// Ruecknahme fallen beide in DENSELBEN Rendervorgang, wenn der Server sofort antwortet -
    /// und das Kaestchen bleibt falsch stehen. In 4c an derselben Bauform gemessen.
    ///
    /// **Die Fixture startet mit GESETZTEM Haken, und der Test hakt AB** (Befund S1-3 der
    /// Vorabpruefung): Startete sie ungehakt und der Test hakte an, waeren Anfangs- und
    /// Endzustand beide "ungehakt" - "optimistisch gesetzt und zurueckgenommen" waere von
    /// "nie gesetzt" nicht zu unterscheiden. Derselbe Zuschnitt, den die Vorabpruefung von
    /// 4c als S2-3 gemeldet hat.
    ///
    /// ZWEI SABOTAGEN, beide Pflicht:
    /// 1. `await Task.Yield()` entfernen -> rot (das Kaestchen bleibt abgehakt).
    /// 2. Das optimistische Setzen und die Ruecknahme GANZ streichen und stattdessen erst
    ///    nach der Antwort setzen -> muss EBENFALLS rot werden. Genau diese Variante blieb
    ///    in der geplanten Fassung gruen.
    [Test]
    public void Ein_Fehler_bei_der_Anwesenheit_nimmt_den_Haken_zurueck()
    {
        var handler = new FehlerBeimSpeichernHandler();
        Services.AddSingleton(ApiMit(handler));
        var cut = Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudDialogProvider>(1);
            builder.CloseComponent();
            builder.OpenComponent<TerminZusagen>(2);
            builder.AddComponentParameter(3, nameof(TerminZusagen.TerminId), 7);
            builder.CloseComponent();
        });
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        // Zora Zimmer ist ANWESEND - MudCheckBox schreibt `checked=""` bei true und laesst
        // es bei false weg (in 4c gemessen).
        var kaestchen = cut.Find("td[data-label='Anwesend'] input[type='checkbox']");
        Assert.That(kaestchen.HasAttribute("checked"), Is.True, "die Fixture startet abgehakt");

        kaestchen.Change(false);
        cut.WaitForState(() => Services.GetRequiredService<ISnackbar>().ShownSnackbars.Any());

        // Der Haken muss WIEDERKOMMEN - das kann nur ein optimistisches Setzen samt
        // Ruecknahme leisten.
        Assert.That(cut.Find("td[data-label='Anwesend'] input[type='checkbox']").HasAttribute("checked"),
            Is.True, "der Haken muss zurueckgenommen, also wieder gesetzt sein");
        Assert.That(Services.GetRequiredService<ISnackbar>().ShownSnackbars.First().Message?.ToString(),
            Is.EqualTo("Die Anwesenheit konnte nicht gespeichert werden."));
    }

    private sealed class FehlerBeimSpeichernHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.PathAndQuery;
            if (anfrage.Method == HttpMethod.Put)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
                { Content = new StringContent("""{"statusCode":500,"message":"kaputt"}""") });
            // Mitglied 33 ist BEREITS anwesend - siehe die Begruendung am Test.
            if (pfad.EndsWith("/anwesenheit")) return Ok(new List<int> { 33 });
            if (pfad.EndsWith("/zusagen"))
                return Ok(new List<ZusageDto> { new(103, 7, 33, "u-3", ZusageStatus.ZUGESAGT) });
            if (pfad.EndsWith("/mitglieder")) return Ok(new List<MitgliedDto> { Mitglied(33, "Zora", "Zimmer") });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }

        private static Task<HttpResponseMessage> Ok<T>(T inhalt) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) });
    }

    /// Der ERFOLGSfall derselben Bauform: Nach dem Klick steht der Haken - und bleibt.
    /// Ohne diesen Test waere "optimistisch setzen" nur im Fehlerfall zugesichert.
    [Test]
    public void Ein_gesetzter_Haken_bleibt_stehen()
    {
        var handler = Bestand();
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        // Zora Zimmer (33) ist noch nicht anwesend - Zeile 2 der sortierten Liste.
        var kaestchen = cut.FindAll("td[data-label='Anwesend'] input[type='checkbox']")[1];
        Assert.That(kaestchen.HasAttribute("checked"), Is.False);

        kaestchen.Change(true);
        cut.WaitForState(() => handler.Aufrufe.Any(a => a.StartsWith("PUT")));

        Assert.That(cut.FindAll("td[data-label='Anwesend'] input[type='checkbox']")[1]
            .HasAttribute("checked"), Is.True);
    }

    [Test]
    public void Der_Statuswechsel_geht_als_PATCH_hinaus()
    {
        var handler = Bestand();
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        // Die erste Zeile ist Carla Baum (Zusage 104, ZUGESAGT).
        cut.FindAll("td[data-label='Zusage'] input")[0].Input("Abge");
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);
        cut.FindAll("div.mud-list-item").First().Click();

        cut.WaitForState(() => handler.Aufrufe.Any(a => a.StartsWith("PATCH")));
        Assert.That(handler.Aufrufe, Does.Contain("PATCH /api/zusagen/104"));
        Assert.That(handler.Ruempfe, Does.Contain("""{"status":"ABGESAGT"}"""));
    }

    /// Der Loeschknopf geht ueber `Tabelle.Zeilenaktionen` hinaus, nicht als Spalte - er
    /// traegt keinen Wert der Zeile. Und der Zeilenklick darf NICHT mitfeuern: Die Sperre
    /// `@onclick:stopPropagation` sitzt seit 4c im Baustein. Hier gibt es zwar keinen
    /// Zeilenklick, aber die Rueckfrage muss den NAMEN nennen.
    [Test]
    public void Das_Entfernen_fragt_mit_dem_Namen_zurueck()
    {
        var handler = Bestand();
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        cut.FindAll("td[data-label='Aktionen'] button")[0].Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count > 0);

        Assert.That(cut.Markup, Does.Contain("Carla Baum"));
        // Der bestaetigende Knopf heisst "Zurücknehmen" - wie die Frage darueber und wie in
        // der Vorlage (confirmLabel), nicht "Löschen" und erst recht nicht "Speichern"
        // (Befund B2 der Handpruefung von 4c, Befund S2-3 der Vorabpruefung von 4d).
        Assert.That(cut.Find("form.fs-rueckfrage button[type='submit']").TextContent.Trim(),
            Is.EqualTo("Zurücknehmen"));

        cut.Find("form.fs-rueckfrage button[type='submit']").Click();
        cut.WaitForState(() => handler.Aufrufe.Any(a => a.StartsWith("DELETE /api/zusagen/")));
        Assert.That(handler.Aufrufe, Does.Contain("DELETE /api/zusagen/104"));
    }

    [Test]
    public void Alle_entfernen_fragt_mit_der_Zahl_zurueck_und_meldet_das_Ergebnis()
    {
        var handler = Bestand();
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        cut.Find("button.fs-zusagen-alle-entfernen").Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count > 0);

        Assert.That(cut.Markup, Does.Contain("alle 4 Zusagen"));
        Assert.That(cut.Find("form.fs-rueckfrage button[type='submit']").TextContent.Trim(),
            Is.EqualTo("Alle entfernen"));

        cut.Find("form.fs-rueckfrage button[type='submit']").Click();
        cut.WaitForState(() => handler.Aufrufe.Any(a => a == "DELETE /api/termine/7/zusagen"));

        Assert.That(Services.GetRequiredService<ISnackbar>().ShownSnackbars.Select(s => s.Message?.ToString()),
            Does.Contain("15 Zusagen entfernt."));
    }

    /// Waehrend das Laden laeuft, steht der Ladezustand da - und zwar sichtbar, nicht nur
    /// im Endzustand. Ohne anhaltbares Laden (`Bremse`) waere diese Zusicherung in beide
    /// Richtungen gruen und beweist nichts (Regel 8 aus 4c).
    [Test]
    public void Zeigt_waehrend_des_Ladens_einen_Ladezustand()
    {
        var handler = Bestand();
        handler.Bremse = new TaskCompletionSource();
        var cut = Liste(handler);

        cut.WaitForState(() => cut.FindAll("[role='status']").Count > 0);
        Assert.That(cut.FindAll("tbody tr"), Is.Empty);

        handler.Bremse.SetResult();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
    }

    /// ABWESENHEITSZUSICHERUNG im zweiten Teil - vor der Umsetzung schon gruen.
    /// SABOTAGE PFLICHT (Befund S1-13): Die Bedingung `@if (zusagen.Count > 0)` um
    /// "Alle entfernen" und den Zaehler entfernen -> dieser Test muss rot werden. Ein
    /// Knopf "Alle entfernen" ueber einer leeren Liste waere sinnlos und gefaehrlich
    /// zugleich.
    [Test]
    public void Ohne_Zusagen_steht_ein_Leertext_und_kein_Entfernen_Knopf()
    {
        var handler = Bestand();
        handler.Zusagen = [];
        handler.Anwesende = [];
        var cut = Liste(handler);

        cut.WaitForState(() => cut.Markup.Contains("Noch keine Musiker angefragt"));
        Assert.That(cut.FindAll("button.fs-zusagen-alle-entfernen"), Is.Empty);
        Assert.That(cut.FindAll("p.fs-zusagen-stand"), Is.Empty);
    }

    /// Die Zusagenfarben der Vorlage: Abgesagte gedaempft, Zugesagte gruen, Offene ohne
    /// Klasse. Der Klartext steht daneben - beides wird zugesichert, damit niemand die
    /// Farbe spaeter fuer die Aussage haelt.
    [Test]
    public void Abgesagte_und_Zugesagte_tragen_ihre_Zeilenfarbe()
    {
        var cut = Liste(Bestand());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        Assert.That(cut.FindAll("tr.fs-zusage-zugesagt"), Has.Count.EqualTo(2));
        Assert.That(cut.FindAll("tr.fs-zusage-abgesagt"), Has.Count.EqualTo(1));
        // Anna Ahrens hat abgesagt und steht in der letzten Zeile.
        Assert.That(cut.Find("tr.fs-zusage-abgesagt").TextContent, Does.Contain("Anna Ahrens"));

        // **Die offene Zeile selbst befragen**, nicht die beiden anderen addieren (Befund
        // S1-8 der Vorabpruefung): "2 + 1 = 3" sagt ueber Bernd Baum nichts. SABOTAGE
        // PFLICHT: in `Zeilenklasse` `_ => null` durch `_ => "fs-zusage-offen"` ersetzen ->
        // diese Zusicherung muss rot werden.
        var offene = cut.FindAll("tbody tr").Single(tr => tr.TextContent.Contains("Bernd Baum"));
        Assert.That(offene.ClassList.Any(c => c.StartsWith("fs-zusage-")), Is.False,
            "die offene Zeile bleibt neutral und traegt gar keine Zusatzklasse");
        // Und der Klartext steht in jeder Zeile - der Zustand haengt nie allein an der Farbe.
        Assert.That(cut.FindAll("td[data-label='Zusage'] input").Select(e => e.GetAttribute("value")),
            Does.Contain("Abgesagt"));
    }

    /// **Alle Zusagen stehen auf einem Schirm**, ohne Blaetterung - wer mit dem Tablet
    /// neben dem Zug steht und hundert Haken setzt, braucht alle Namen untereinander.
    /// 105 ist die reale Groesse des Zuges nach der Altdaten-Uebernahme.
    /// NICHT ueber `div.mud-table-pagination` pruefen: Das Element bleibt im DOM, auch
    /// ohne Pager - nur leer (am 2026-09-12 gemessen).
    [Test]
    public void Alle_Zusagen_stehen_auf_einem_Schirm()
    {
        var handler = Bestand();
        handler.Zusagen = [.. Enumerable.Range(1, 105)
            .Select(i => new ZusageDto(1000 + i, 7, 1000 + i, $"u-{i}", ZusageStatus.ZUGESAGT))];
        handler.Mitglieder = [.. Enumerable.Range(1, 105)
            .Select(i => Mitglied(1000 + i, "Vor" + i, "Nach" + i))];
        var cut = Liste(handler);

        cut.WaitForState(() => cut.FindAll("tbody tr").Count > 25);

        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(105));
        Assert.That(cut.FindAll("div.mud-table-pagination button"), Is.Empty);
    }

    /// **Befund B5 der Modulpruefung.** Bis dahin lag `Ladehelfer.Notfalls` um die
    /// Mitgliederliste - der Helfer, dessen eigener Kommentar das fuer ein Auswahlfeld
    /// verbietet. Gemessen: null Eintraege, kein Alert, kein Hinweistext. Verloren ging
    /// GENAU EINE Handlung ("Musiker anfragen"), und zwar ohne dass der Benutzer erfuhr,
    /// warum - dieselbe Sackgasse wie B1 der Modulpruefung der Terminliste.
    ///
    /// SABOTAGE PFLICHT: in `Laden` wieder `Ladehelfer.Notfalls(Api.Mitglieder())` ->
    /// dieser Test wird rot.
    [Test]
    public void Faellt_die_Mitgliederliste_aus_sagt_der_Reiter_es_am_Auswahlfeld()
    {
        var handler = Bestand();
        handler.MitgliederFehlen = true;
        var cut = Liste(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        // Die Meldung steht dort, wo das leere Feld steht - und nennt den Grund.
        cut.WaitForState(() => cut.FindAll("div.fs-mitgliederfehler").Count > 0);
        Assert.That(cut.Find("div.fs-mitgliederfehler").TextContent,
            Does.Contain("Mitgliederverzeichnis nicht erreichbar"));

        // **Der Rest des Reiters bleibt bedienbar** - das ist der Grund, warum die Meldung
        // NICHT in den `fehler` des Ladezustands geht: Der ersetzte die ganze Liste.
        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(4));
        Assert.That(cut.Find("p.fs-zusagen-stand").TextContent, Does.Contain("2 zugesagt"));
        // Die dokumentierte Notfalldarstellung: die Id statt des Namens - in jeder Zeile.
        Assert.That(cut.FindAll("td[data-label='Name']").Select(z => z.TextContent.Trim()),
            Is.EqualTo(new[] { "#33", "#34", "#32", "#31" }));

        cut.Find("button.fs-zusagen-abhaken").Click();
        cut.WaitForState(() => handler.Aufrufe.Any(a => a.StartsWith("PUT")));
        Assert.That(handler.Aufrufe, Does.Contain("PUT /api/termine/7/anwesenheit"));
    }

    /// ABWESENHEITSZUSICHERUNG - im Normalfall steht dort nichts. SABOTAGE PFLICHT:
    /// `mitgliederfehler` unbedingt setzen -> dieser Test wird rot.
    [Test]
    public void Ohne_Ladefehler_steht_keine_Meldung_ueber_dem_Anfragefeld()
    {
        var cut = Liste(Bestand());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        Assert.That(cut.FindAll("div.fs-mitgliederfehler"), Is.Empty);
        Assert.That(cut.FindAll("[role='alert']"), Is.Empty);
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));
        var cut = Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<TerminZusagen>(1);
            builder.AddComponentParameter(2, nameof(TerminZusagen.TerminId), 7);
            builder.CloseComponent();
        });

        cut.WaitForState(() => cut.FindAll("[role='alert']").Count > 0);
        Assert.That(cut.Find("[role='alert']").TextContent, Is.Not.Empty);
    }
}
