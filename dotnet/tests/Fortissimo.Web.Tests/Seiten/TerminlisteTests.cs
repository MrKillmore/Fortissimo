using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Kunden;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Shared.Termine;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TerminlisteTests : SeitenTestBasis
{
    /// **Der Zweig fuer `?jahr=` steht VOR dem Sammelzweig** (Regel 9 aus 4c): `GET termine`
    /// liefert je nach Abfrageparameter eine ANDERE Form. Ein Handler, der beide gleich
    /// beantwortet, macht die Zusicherung "die Agenda laedt ein Jahr, die Tabelle alle"
    /// wertlos - und genau das ist in 4c an einer anderen Stelle passiert.
    private sealed class ApiHandler : HttpMessageHandler
    {
        /// **Je Jahr eine EIGENE Liste** (Befund B3 der Modulpruefung). Ein Handler, der
        /// jedes `?jahr=` gleich beantwortet, kann "der Filter laedt nach" nicht von "der
        /// Filter tut nichts" unterscheiden - die Sabotage "`JahrGewaehlt` laedt nichts
        /// nach" blieb damit gruen, obwohl kein Test das Jahr je umstellte. Ein Jahr ohne
        /// Eintrag antwortet mit einer leeren Liste, wie der Server.
        public Dictionary<int, List<TerminMitZusagenDto>> Jahrestermine { get; } = [];
        public List<TerminMitVorgaengenDto> AlleTermine { get; set; } = [];
        /// **Ein Jahr UEBER dem laufenden.** Sonst ist das laufende Jahr zugleich das
        /// juengste, und die Zusicherung "laufendes Jahr, wenn es Termine hat" laesst sich
        /// nicht von "juengstes Jahr" unterscheiden - eine bedingungslose Vorbelegung auf
        /// `jahre[0]` bliebe gruen (Befund S1-5 der Vorabpruefung).
        public List<int> Jahre { get; set; } = [Jetzt + 1, Jetzt, Jetzt - 1];
        public List<TerminartDto> Terminarten { get; set; } = [];
        public List<KundeDto> Kunden { get; set; } = [];
        public bool TerminartenFehlen { get; set; }

        /// Die Gesamtliste der Tabellenansicht faellt aus - die Agenda hat ihre Termine
        /// aber laengst (Befund B2 der Modulpruefung).
        public bool AlleTermineFehlen { get; set; }

        /// Die Jahresliste faellt aus - das laufende Jahr bleibt stehen (Befund B7).
        public bool JahreFehlen { get; set; }

        /// Jeder Pfad, den die Seite abgefragt hat - in der Reihenfolge des Eingangs.
        public List<string> Pfade { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.PathAndQuery;
            Pfade.Add(pfad);

            if (pfad.Contains("termine?jahr="))
            {
                var gewaehlt = int.Parse(pfad[(pfad.IndexOf("jahr=", StringComparison.Ordinal) + 5)..],
                    System.Globalization.CultureInfo.InvariantCulture);
                return Task.FromResult(Json(Jahrestermine.TryGetValue(gewaehlt, out var liste)
                    ? liste
                    : new List<TerminMitZusagenDto>()));
            }
            if (pfad.EndsWith("/termine/pruefung"))
                return Task.FromResult(Json(new List<TerminPruefungDto>
                {
                    new(77, "Altlast", new DateTime(2025, 5, 1), TerminStatus.BESTAETIGT, true, false, false, false),
                }));
            if (pfad.EndsWith("/termine/jahre"))
                return Task.FromResult(JahreFehlen ? Ausfall("Jahresliste nicht erreichbar") : Json(Jahre));
            if (pfad.EndsWith("/termine"))
                return Task.FromResult(AlleTermineFehlen
                    ? Ausfall("Gesamtliste nicht erreichbar")
                    : Json(AlleTermine));
            if (pfad.EndsWith("/terminarten"))
                return Task.FromResult(TerminartenFehlen ? Ausfall("kaputt") : Json(Terminarten));
            if (pfad.EndsWith("/kunden"))
                return Task.FromResult(Json(Kunden));

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }

        private static HttpResponseMessage Json<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };

        /// Eine abgeschlossene Antwort mit Fehlerstatus - ein `ApiFehler`, kein
        /// Verbindungsabbruch. Die Meldung je Endpunkt eigen, damit ein Test sie
        /// auseinanderhalten kann.
        private static HttpResponseMessage Ausfall(string meldung) =>
            new(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent($$"""{"statusCode":500,"message":"{{meldung}}"}"""),
            };
    }

    /// Die Fixture-Regel: Jeder Nachschlagewert ist der ZWEITE seiner Liste, nie der erste,
    /// und jede Liste hat mehr als einen Eintrag. Terminart 8 ist die zweite von zwei,
    /// Kunde 4 der zweite von zwei - loeste die Seite die Ids nicht wirklich auf, sondern
    /// naehme den ersten Eintrag, waeren die Zusicherungen unten rot.
    /// Kein fest verdrahtetes Jahr: Der Test soll 2027 genauso bestehen wie 2026.
    private static int Jetzt => DateTime.UtcNow.Year;

    private static TerminartDto Art(int id, string wert) => new(id, wert, 0, true, null, true, null, []);

    private static KundeDto Kunde(int id, string name) => new(id, null, name, KundeStatus.KUNDE,
        null, null, null, null, null, null, null, null, null, null, null, null, null, DateTime.UnixEpoch);

    private static DateTime Tag(int jahr, int monat, int tag) =>
        new(jahr, monat, tag, 0, 0, 0, DateTimeKind.Utc);

    private static TerminMitZusagenDto Agenda(int id, string bezeichnung, DateTime datum,
        int terminartId = 8, int? kundeId = 4, TerminStatus status = TerminStatus.BESTAETIGT,
        int gesamt = 12, int zugesagt = 7, int offen = 3) =>
        new(id, null, bezeichnung, datum, terminartId, kundeId, 50000, status, true,
            "Marktplatz", "19:00", "Halle", "18:00", 180, 90, "Ablauf", null, null, DateTime.UnixEpoch,
            [], new ZusageZahlenDto(gesamt, zugesagt, offen));

    /// `preisCent` ist ausdruecklich dreiwertig: ein Betrag, `null` ("nicht erfasst") und
    /// `0` ("kostenlos"). Die Vorgabe 50000 ist der Betrag - die beiden anderen Faelle
    /// setzt `Die_Preisspalte_unterscheidet…` eigens.
    private static TerminMitVorgaengenDto Zeile(int id, string bezeichnung, DateTime datum,
        int terminartId = 8, int? kundeId = 4, SpielauftragStatus? auftrag = SpielauftragStatus.VERSENDET,
        RechnungStatus? rechnung = RechnungStatus.BEZAHLT, int? preisCent = 50000) =>
        new(id, null, bezeichnung, datum, terminartId, kundeId, preisCent, TerminStatus.BESTAETIGT, true,
            "Marktplatz", "19:00", "Halle", "18:00", 180, 90, "Ablauf", null, null, DateTime.UnixEpoch,
            [],
            auftrag is { } a ? new TerminSpielauftragDto(a) : null,
            rechnung is { } r ? new TerminRechnungDto(r) : null);

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(ApiHandler handler)
    {
        Services.AddSingleton(ApiMit(handler));
        return MitDialogen<Termine>();
    }

    private static ApiHandler Bestand() => new()
    {
        Terminarten = [Art(3, "Probe"), Art(8, "Straßenumzug")],
        Kunden = [Kunde(2, "Ortsamt"), Kunde(4, "Schützenverein Grolland")],
        // **Zwei Jahre mit VERSCHIEDENEM Inhalt** (Befund B3): Erst damit laesst sich
        // "der Jahresfilter laedt nach" ueberhaupt beobachten - ein umgestelltes Jahr muss
        // andere Termine zeigen, nicht nur einen anderen Pfad erzeugen.
        Jahrestermine =
        {
            [Jetzt] = [Agenda(11, "Osterumzug", Tag(Jetzt, 4, 5)), Agenda(12, "Schützenfest", Tag(Jetzt, 6, 14))],
            [Jetzt - 1] = [Agenda(21, "Laternenumzug", Tag(Jetzt - 1, 11, 8))],
        },
        // **Zwei VERSCHIEDENE Kunden.** Truege die zweite Zeile den Vorgabekunden 4, traefe
        // die Suche nach "Grolland" beide, und `WaitForState(() => !Markup.Contains(...))`
        // liefe in die Zeitueberschreitung (Befund S1-2 der Vorabpruefung).
        AlleTermine = [Zeile(11, "Osterumzug", Tag(Jetzt, 4, 5)),
                       Zeile(9, "Herbstkonzert", Tag(Jetzt - 1, 10, 3), kundeId: 2)],
    };

    [Test]
    public void Die_Agenda_ist_die_Standardansicht_und_laedt_ein_Jahr()
    {
        var handler = Bestand();
        var cut = Seite(handler);

        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        // Die Agenda gruppiert nach Monat und nennt den Monat im Klartext.
        Assert.That(cut.Markup, Does.Contain($"April {Jetzt}"));
        Assert.That(cut.Markup, Does.Contain($"Juni {Jetzt}"));
        // Und sie hat genau EIN Jahr geholt - das LAUFENDE, nicht das juengste der Liste
        // (das waere Jetzt+1). Ohne diese Zusicherung bliebe eine bedingungslose
        // Vorbelegung auf `jahre[0]` gruen (Befund S1-5).
        Assert.That(handler.Pfade.Last(p => p.Contains("termine?jahr=")),
            Does.EndWith($"jahr={Jetzt}"));
        Assert.That(handler.Pfade.Any(p => p.EndsWith("/termine")), Is.False);
    }

    /// Die Vorbelegung des Jahres: das laufende, wenn es Termine hat - sonst das juengste
    /// vorhandene, damit die Ansicht nicht leer startet (wortgleich zur Vorlage).
    [Test]
    public void Ohne_Termine_im_laufenden_Jahr_wird_das_juengste_vorhandene_gewaehlt()
    {
        var handler = Bestand();
        handler.Jahre = [Jetzt - 2, Jetzt - 3];
        var cut = Seite(handler);

        cut.WaitForState(() => handler.Pfade.Any(p => p.Contains("termine?jahr=")));

        Assert.That(handler.Pfade.Last(p => p.Contains("termine?jahr=")),
            Does.EndWith($"jahr={Jetzt - 2}"));
    }

    [Test]
    public void Der_Umschalter_holt_fuer_die_Tabelle_alle_Termine()
    {
        var handler = Bestand();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.Find("button[aria-pressed][data-wert='tabelle']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));

        Assert.That(handler.Pfade.Any(p => p.EndsWith("/termine")), Is.True);
        // Und der Schalter sagt seinen Zustand an - als Zeichenkette, sonst rendert
        // Blazor das Attribut bei false gar nicht (Befund aus 4c, Aufgabe 5).
        Assert.That(cut.Find("button[data-wert='tabelle']").GetAttribute("aria-pressed"), Is.EqualTo("true"));
        Assert.That(cut.Find("button[data-wert='agenda']").GetAttribute("aria-pressed"), Is.EqualTo("false"));
    }

    /// Die Ids werden wirklich aufgeloest - Terminart 8 ist die ZWEITE der Liste, Kunde 4
    /// der zweite. Naehme die Seite den ersten Eintrag, staende hier "Probe"/"Ortsamt".
    [Test]
    public void Die_Tabelle_loest_Terminart_und_Kunde_auf()
    {
        var handler = Bestand();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        cut.Find("button[data-wert='tabelle']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));

        Assert.That(cut.Find("td[data-label='Terminart']").TextContent, Does.Contain("Straßenumzug"));

        SpalteEinblenden<TerminMitVorgaengenDto>(cut, "Kunde");

        // Zellengenau statt ueber den Rumpf: Seit die Fixture zwei VERSCHIEDENE Kunden
        // traegt (Befund S1-2), steht "Ortsamt" zu Recht in der zweiten Zeile - eine
        // Abwesenheitszusicherung darauf waere falsch. Jede Zelle einzeln ist ohnehin die
        // schaerfere Probe: Naehme die Seite statt der Id den ersten Eintrag der Liste,
        // stuende hier zweimal "Ortsamt".
        var kundenzellen = cut.FindAll("td[data-label='Kunde']").Select(z => z.TextContent.Trim()).ToList();
        Assert.That(kundenzellen, Is.EqualTo(new[] { "Schützenverein Grolland", "Ortsamt" }));
    }

    /// Der Stand der Abrechnung als zuschaltbare Spalten - die Vorlage hat sie eigens
    /// ergaenzt, damit sich "welche Rechnung ist noch offen?" ohne Oeffnen beantworten
    /// laesst. Ein Termin ohne Vorgang zeigt den Gedankenstrich, nicht "Offen".
    [Test]
    public void Spielauftrag_und_Rechnung_stehen_als_zuschaltbare_Spalten_bereit()
    {
        var handler = Bestand();
        handler.AlleTermine = [Zeile(11, "Osterumzug", Tag(Jetzt, 4, 5)),
                               Zeile(9, "Herbstkonzert", Tag(Jetzt - 1, 10, 3), kundeId: 2,
                                     auftrag: null, rechnung: null)];
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        cut.Find("button[data-wert='tabelle']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));

        SpalteEinblenden<TerminMitVorgaengenDto>(cut, "Spielauftrag");
        SpalteEinblenden<TerminMitVorgaengenDto>(cut, "Rechnung");

        var auftrag = cut.FindAll("td[data-label='Spielauftrag']").Select(z => z.TextContent.Trim()).ToList();
        var rechnung = cut.FindAll("td[data-label='Rechnung']").Select(z => z.TextContent.Trim()).ToList();
        Assert.That(auftrag, Does.Contain("Versendet"));
        Assert.That(auftrag, Does.Contain("–"));
        Assert.That(rechnung, Does.Contain("Bezahlt"));
        Assert.That(rechnung, Does.Contain("–"));
    }

    /// Die Vorlage sucht ueber Bezeichnung, Terminart UND Kunde - unabhaengig davon, ob die
    /// Kundenspalte eingeblendet ist. `Spalte<T>.ImmerSuchen` ist die ausdrueckliche
    /// Ausnahme dafuer (4c, Aufgabe 2, Schritt 11).
    /// GEGENPROBE PFLICHT: Eine andere verborgene Spalte OHNE die Kennzeichnung darf
    /// weiterhin nicht filtern - sonst verschwinden Zeilen aus einem Grund, den niemand
    /// sieht.
    [Test]
    public void Die_Suche_trifft_den_Kunden_auch_wenn_seine_Spalte_verborgen_ist()
    {
        var handler = Bestand();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        cut.Find("button[data-wert='tabelle']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));

        cut.Find("input[type='search']").Input("Grolland");
        cut.WaitForState(() => !cut.Markup.Contains("Herbstkonzert"));

        Assert.That(cut.Markup, Does.Contain("Osterumzug"));

        // Gegenprobe: "Marktplatz" steht in der verborgenen Spalte Auftrittsort, die KEIN
        // ImmerSuchen traegt - sie darf nicht filtern, es bleibt also alles stehen bzw.
        // nichts wird gefunden.
        cut.Find("input[type='search']").Input("Marktplatz");
        cut.WaitForState(() => !cut.Markup.Contains("Osterumzug"));
        Assert.That(cut.Markup, Does.Not.Contain("Herbstkonzert"));
    }

    [Test]
    public void Ein_Klick_auf_eine_Zeile_fuehrt_zur_Bearbeiten_Seite()
    {
        var handler = Bestand();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        cut.Find("button[data-wert='tabelle']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));

        cut.Find("tbody tr").Click();

        var navigation = Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.EndWith("/termine/11/bearbeiten"));
    }

    /// In der Agenda fuehrt kein Zeilenklick, sondern ein echter Verweis - nur der ist per
    /// Tabulator erreichbar und laesst sich im Kontextmenue oeffnen (Lehre 4 aus Plan 3).
    [Test]
    public void Eine_Agendazeile_ist_ein_echter_Verweis()
    {
        var cut = Seite(Bestand());
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        var zeile = cut.FindAll("a.fs-agendazeile").First();
        Assert.That(zeile.GetAttribute("href"), Is.EqualTo("/termine/11/bearbeiten"));
    }

    /// Der Zusage-Fortschritt ist die Auskunft, fuer die es die Agenda gibt - und seine
    /// Farbe sagt "besetzt" ohne Lesen. Die Zahl steht in beiden Faellen da.
    [Test]
    public void Die_Agenda_zeigt_den_Zusagestand_und_faerbt_ihn_bei_voller_Besetzung()
    {
        var handler = Bestand();
        handler.Jahrestermine[Jetzt] =
        [
            Agenda(11, "Osterumzug", Tag(Jetzt, 4, 5), gesamt: 12, zugesagt: 7, offen: 3),
            Agenda(12, "Schützenfest", Tag(Jetzt, 6, 14), gesamt: 12, zugesagt: 12, offen: 0),
        ];
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(cut.Markup, Does.Contain("7/12 zugesagt"));
        Assert.That(cut.Markup, Does.Contain("12/12 zugesagt"));
        // Nur der volle Termin ist gruen.
        Assert.That(cut.FindAll("span.fs-agendazusagen-voll"), Has.Count.EqualTo(1));
        Assert.That(cut.Find("span.fs-agendazusagen-voll").TextContent.Trim(),
            Is.EqualTo("12/12 zugesagt"));
    }

    /// Der Datumsblock - Wochentag und Tag, beide ueber `Anzeige` mit fester Kultur.
    /// Die Vorlage prueft dasselbe in `gruppierung.test.ts` (`tagKurz`); der Plan hatte
    /// diesen einen der sechs Faelle zunaechst ausgelassen (Vorabpruefung, Abschnitt 2).
    /// Der 5. April 2026 ist ein SONNTAG - unter en-US stuende hier "Sun".
    [Test]
    public void Die_Agendazeile_traegt_Wochentag_und_Tag()
    {
        var handler = Bestand();
        handler.Jahrestermine[Jetzt] = [Agenda(11, "Osterumzug", new DateTime(2026, 4, 5, 0, 0, 0, DateTimeKind.Utc))];
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(cut.Find("span.fs-agendatag-wochentag").TextContent.Trim(), Is.EqualTo("So"));
        Assert.That(cut.Find("span.fs-agendatag-tag").TextContent.Trim(), Is.EqualTo("05"));
    }

    /// Stornierte Termine werden zurueckgenommen, nicht bunter gemacht - und der Zustand
    /// haengt nie allein an der Farbe: Der Klartext steht daneben (globale Vorgabe).
    [Test]
    public void Ein_stornierter_Termin_wird_gedaempft_und_beim_Namen_genannt()
    {
        var handler = Bestand();
        handler.Jahrestermine[Jetzt] = [Agenda(11, "Osterumzug", Tag(Jetzt, 4, 5), status: TerminStatus.STORNIERT)];
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(cut.Find("a.fs-agendazeile").ClassList, Does.Contain("fs-agenda-storniert"));
        Assert.That(cut.Markup, Does.Contain("Storniert"));
    }

    /// "Keiner" ist ein Platzhalter-Kunde aus dem Altsystem fuer interne Termine - in der
    /// Karte nur Rauschen (wortgleich zur Vorlage).
    /// ABWESENHEITSZUSICHERUNG. SABOTAGE PFLICHT: In `Terminagenda.Zweitzeile` die
    /// "Keiner"-Pruefung entfernen (`var echterKunde = kunde;`) -> dieser Test muss rot
    /// werden. Er hat zwar Zaehne (die Zweitzeile nennt den Kunden sonst), aber das
    /// Rot-vor-Gruen-Muster beweist bei einer Abwesenheit nichts (Befund S1-13).
    [Test]
    public void Der_Platzhalterkunde_Keiner_steht_nicht_in_der_Agendazeile()
    {
        var handler = Bestand();
        handler.Kunden = [Kunde(2, "Ortsamt"), Kunde(4, "Keiner")];
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(cut.Markup, Does.Not.Contain("Keiner"));
        // Die uebrigen Angaben der Zweitzeile stehen weiterhin da.
        Assert.That(cut.Markup, Does.Contain("Straßenumzug"));
    }

    /// Ausfalltoleranz: Eine ausgefallene NEBENliste kostet Namen, nicht die Liste
    /// (`Ladehelfer.Notfalls`). Die Termine selbst stehen weiter da, die Terminart als "#8".
    [Test]
    public void Ein_Ausfall_der_Terminarten_kostet_nur_den_Namen()
    {
        var handler = Bestand();
        handler.TerminartenFehlen = true;
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(cut.Markup, Does.Contain("#8"));
        Assert.That(cut.Markup, Does.Not.Contain("Termine konnten nicht geladen werden"));
    }

    /// Die Hauptliste dagegen ist ausdruecklich NICHT geschuetzt - faellt sie aus, gehoert
    /// das gemeldet, nicht verschwiegen. `NetzwerkfehlerHandler` kommt aus SeitenTestBasis.
    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));
        var cut = MitDialogen<Termine>();

        cut.WaitForState(() => cut.FindAll("[role='alert']").Count > 0);

        Assert.That(cut.Find("[role='alert']").TextContent, Is.Not.Empty);
    }

    [Test]
    public void Ohne_Termine_im_Jahr_steht_ein_Leertext_der_das_Jahr_nennt()
    {
        var handler = Bestand();
        handler.Jahrestermine.Clear();
        var cut = Seite(handler);

        // NICHT auf `cut.Markup.Contains("2026")` pruefen: Das Jahres-Auswahlfeld traegt
        // die Jahreszahl ohnehin als `value`-Attribut, die Zusicherung waere auch ohne
        // Jahr im Leertext gruen (Befund S1-6 der Vorabpruefung). An den ganzen Satz binden.
        cut.WaitForState(() => cut.Markup.Contains("keine Termine angelegt"));

        Assert.That(cut.Markup, Does.Contain($"Für {Jetzt} sind keine Termine angelegt."));
    }

    /// **Befund B2 der Modulpruefung.** `Ladezustand` zeigt bei gesetztem `Fehler` die
    /// Meldung STATT des Inhalts; `fehler` wurde beim Ansichtswechsel nie genullt. Ein
    /// einzelner fehlgeschlagener Abruf der Gesamtliste machte damit auch die Agenda
    /// unbrauchbar, obwohl ihre Termine im Speicher stehen.
    /// SABOTAGE: `fehler = null;` aus `Umschalten` entfernen -> dieser Test wird rot.
    [Test]
    public void Ein_Fehler_der_Tabellenansicht_bleibt_nicht_in_der_Agenda_stehen()
    {
        var handler = Bestand();
        handler.AlleTermineFehlen = true;
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.Find("button[data-wert='tabelle']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Gesamtliste nicht erreichbar"));
        Assert.That(cut.Markup, Does.Not.Contain("Osterumzug"), "Die Tabelle zeigt den Fehler statt Zeilen.");

        cut.Find("button[data-wert='agenda']").Click();

        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        Assert.That(cut.Markup, Does.Not.Contain("Gesamtliste nicht erreichbar"));
    }

    /// **Befund B6 der Modulpruefung.** Der Datumsblock trug `aria-hidden`, und der Tag
    /// steht nirgends sonst in der Zeile: Die Zweitzeile nennt Terminart, Kunde, Ort und
    /// Uhrzeit, die Gruppenueberschrift nur Monat und Jahr. Ein Vorleseprogramm erfuhr den
    /// Tag also nie - bei einer Terminplanung die wichtigste Angabe der Zeile.
    /// Gemessen wird die ZUGAENGLICHE Ausgabe, nicht das Attribut: alles, was nach dem
    /// Entfernen der ausdruecklich versteckten Teilbaeume uebrig bleibt.
    /// SABOTAGE: `aria-hidden="true"` an `span.fs-agendatag` zurueckstellen -> rot.
    [Test]
    public void Die_Agendazeile_nennt_den_Tag_auch_dem_Vorleseprogramm()
    {
        var handler = Bestand();
        handler.Jahrestermine[Jetzt] = [Agenda(11, "Osterumzug", new DateTime(2026, 4, 5, 0, 0, 0, DateTimeKind.Utc))];
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        var vorgelesen = Vorlesetext(cut.Find("a.fs-agendazeile"));

        Assert.That(vorgelesen, Does.Contain("05"), "Der Tag der Zeile.");
        Assert.That(vorgelesen, Does.Contain("So"), "Der Wochentag der Zeile.");
        // Gegenprobe: Der Rest der Zeile ist ohnehin zugaenglich - ohne sie waere die
        // Zusicherung auch dann gruen, wenn `Vorlesetext` schlicht alles entfernte.
        Assert.That(vorgelesen, Does.Contain("Osterumzug"));
    }

    /// Was ein Vorleseprogramm von einem Element hoert: sein Text ohne die Teilbaeume, die
    /// ausdruecklich `aria-hidden="true"` tragen. Auf einer Kopie, damit der Renderbaum des
    /// Tests unberuehrt bleibt.
    private static string Vorlesetext(AngleSharp.Dom.IElement element)
    {
        var kopie = (AngleSharp.Dom.IElement)element.Clone(true);
        foreach (var versteckt in kopie.QuerySelectorAll("[aria-hidden='true']").ToList())
            versteckt.Remove();
        return kopie.TextContent;
    }

    /// **Befund B7 der Modulpruefung.** Faellt `termine/jahre` aus, bleibt das laufende Jahr
    /// stehen und die Agenda funktioniert - das Bedienelement aber nicht: `Auswahlfeld`
    /// sucht den Eintrag zum gesetzten Wert und faende in einer leeren Liste keinen. Ueber
    /// einer Agenda, die sehr wohl ein Jahr zeigt, stand ein leeres Pflichtfeld "Jahr".
    /// SABOTAGE: in `Termine.Jahre` wieder bedingungslos `jahre` nehmen -> rot.
    [Test]
    public void Ohne_Jahresliste_steht_wenigstens_das_laufende_Jahr_im_Feld()
    {
        var handler = Bestand();
        handler.JahreFehlen = true;
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(cut.Find("input[name='jahr']").GetAttribute("value"), Is.EqualTo($"{Jetzt}"));
    }

    /// ABWESENHEITSZUSICHERUNG - sie ist vor der Umsetzung schon gruen, "rot sehen" beweist
    /// hier also nichts. SABOTAGE PFLICHT (Lehre aus 4c, Aufgabe 8): Das Jahresfeld
    /// bedingungslos rendern -> dieser Test muss rot werden. Ergebnis in den Bericht.
    [Test]
    public void In_der_Tabellenansicht_gibt_es_keinen_Jahresfilter()
    {
        var cut = Seite(Bestand());
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        Assert.That(cut.FindAll("input[name='jahr']"), Is.Not.Empty);

        cut.Find("button[data-wert='tabelle']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));

        Assert.That(cut.FindAll("input[name='jahr']"), Is.Empty);
    }

    /// **Befund B3 der Modulpruefung** - die eigentliche Neuerung dieser Seite (Merker
    /// fortissimo-terminliste-jahresfilter) war bis dahin vollstaendig unbeobachtet: Kein
    /// Test waehlte je ein anderes Jahr, und der Testhandler haette den Unterschied gar
    /// nicht zeigen koennen. Geprueft wird der INHALT, nicht nur der abgefragte Pfad.
    /// SABOTAGE: In `JahrGewaehlt` das Nachladen streichen (`jahr = j;` statt
    /// `jahr = j; await JahrLaden();`) -> dieser Test wird rot.
    [Test]
    public void Ein_anderes_Jahr_zeigt_die_Termine_dieses_Jahres()
    {
        var handler = Bestand();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        // Das Jahresfeld ist ein MudAutocomplete: tippen, warten, den Eintrag klicken.
        cut.Find("input[name='jahr']").Input($"{Jetzt - 1}");
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);
        cut.Find("div.mud-list-item").Click();

        cut.WaitForState(() => cut.Markup.Contains("Laternenumzug"));
        Assert.That(cut.Markup, Does.Not.Contain("Osterumzug"));
        Assert.That(handler.Pfade.Last(p => p.Contains("termine?jahr=")), Does.EndWith($"jahr={Jetzt - 1}"));
    }

    /// **Befund B5 der Modulpruefung.** Die Preisspalte traegt die einzige bewusste
    /// FACHLICHE Abweichung von der Vorlage: Die prueft `falsy` und zeigt fuer "nicht
    /// erfasst" wie fuer "kostenlos" dasselbe; 4d macht aus der Unterscheidung eine Regel
    /// (kein Preis heisst kein Abrechnungsreiter, Preis 0 heisst Spielauftrag ohne
    /// Rechnung, nachgereichte Entscheidung 3). Zugesichert war sie nicht - jede Zeile
    /// beider Fixtures trug 50000, und die Spalte ist verborgen.
    /// SABOTAGE: die Spalte auf `t => "kostenlos"` verkuerzen -> dieser Test wird rot.
    [Test]
    public void Die_Preisspalte_unterscheidet_nicht_erfasst_von_kostenlos()
    {
        var handler = Bestand();
        handler.AlleTermine =
        [
            Zeile(11, "Osterumzug", Tag(Jetzt, 4, 5)),
            Zeile(9, "Herbstkonzert", Tag(Jetzt - 1, 10, 3), kundeId: 2, preisCent: null),
            Zeile(7, "Platzkonzert", Tag(Jetzt - 1, 8, 1), kundeId: 2, preisCent: 0),
        ];
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        cut.Find("button[data-wert='tabelle']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Platzkonzert"));

        SpalteEinblenden<TerminMitVorgaengenDto>(cut, "Preis");

        Assert.That(cut.FindAll("td[data-label='Preis']").Select(z => z.TextContent.Trim()),
            Is.EqualTo(new[] { "500,00 €", "–", "kostenlos" }));
    }

    /// **Befund B8 und B12 der Modulpruefung** - die Befundklasse aus 4c, unveraendert: Ein
    /// falsches Sprungziel und ein weggefallener Druckknopf bleiben lautlos.
    /// SABOTAGE: `Href="/termine/neu"` auf `/kaputt` stellen bzw. `DruckTitel="Termine"`
    /// entfernen -> dieser Test wird rot.
    [Test]
    public void Der_Knopf_fuehrt_zum_Anlegen_und_die_Tabelle_laesst_sich_drucken()
    {
        var cut = Seite(Bestand());
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(cut.FindAll("a").Single(a => a.TextContent.Contains("Neuer Termin")).GetAttribute("href"),
            Is.EqualTo("/termine/neu"));

        cut.Find("button[data-wert='tabelle']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));

        Assert.That(cut.FindAll("button").Any(b => b.TextContent.Contains("Drucken")), Is.True,
            "Ohne DruckTitel faellt der Druckknopf ersatzlos weg.");
    }

    /// **Befund B12 der Modulpruefung.** `Kennung` speist den `Reihenfolgespeicher`, aus dem
    /// die naechste Aufgabe blaettern soll - faellt sie weg, merkt es erst diese.
    /// SABOTAGE: `Kennung="@KennungVon"` aus `Termine.razor` entfernen -> rot.
    [Test]
    public void Die_Tabelle_merkt_sich_die_Reihenfolge_fuer_das_Blaettern()
    {
        var speicher = new Bausteine.ReihenfolgespeicherFake();
        Services.AddSingleton<Fortissimo.Web.Bausteine.IReihenfolgespeicher>(speicher);

        var cut = Seite(Bestand());
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        cut.Find("button[data-wert='tabelle']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));

        // Die gemerkte Reihenfolge ist die der angezeigten Zeilen, nicht irgendeine.
        cut.WaitForState(() => speicher.Stand.ContainsKey("termine"));
        Assert.That(speicher.Stand["termine"], Is.EqualTo(new[] { 11, 9 }));
    }

    /// **Befund B12 der Modulpruefung.** `emptyMessage` steht woertlich in der
    /// Nebenfunktionsliste des Briefs. Anders als in der Agenda nennt der Satz kein Jahr -
    /// die Tabelle zeigt alle Jahre.
    /// SABOTAGE: `LeerText="Noch keine Termine angelegt."` aendern -> rot.
    [Test]
    public void Ohne_Termine_nennt_die_Tabelle_ihren_Leerfall()
    {
        var handler = Bestand();
        handler.AlleTermine = [];
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.Find("button[data-wert='tabelle']").Click();

        cut.WaitForState(() => cut.Markup.Contains("Noch keine Termine angelegt."));
    }

    /// **Befund B9 der Modulpruefung.** Der laufende Monat wird hervorgehoben, damit "was
    /// ist jetzt dran" beim Ueberfliegen ins Auge faellt - bis dahin hatte
    /// `Monatsgruppen.LaufenderMonat()` keinen Nutzer, den ein Test beobachtet.
    /// SABOTAGE: `Typo="@(gruppe.Schluessel == laufenderMonat ? Typo.h6 : Typo.overline)"`
    /// auf `Typo="Typo.overline"` verkuerzen -> dieser Test wird rot.
    [Test]
    public void Der_laufende_Monat_steht_groesser_als_die_uebrigen()
    {
        var handler = Bestand();
        var jetzt = DateTime.UtcNow;
        var spaeter = jetzt.AddMonths(2);
        handler.Jahrestermine[Jetzt] =
        [
            Agenda(11, "Osterumzug", Tag(jetzt.Year, jetzt.Month, 1)),
            Agenda(12, "Schützenfest", Tag(spaeter.Year, spaeter.Month, 1)),
        ];
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        var ueberschriften = cut.FindAll("section h2");
        Assert.That(ueberschriften, Has.Count.EqualTo(2));
        Assert.That(ueberschriften[0].ClassList, Does.Contain("mud-typography-h6"),
            "Der laufende Monat steht hervorgehoben.");
        Assert.That(ueberschriften[1].ClassList, Does.Contain("mud-typography-overline"),
            "Jeder andere in der grauen Kleinschrift.");
    }

    /// **Befund B11 der Modulpruefung.** Terminart und Kunde der Zweitzeile waren ueber den
    /// Platzhalterkunden gedeckt, Auftrittsort und Uhrzeit von keiner Zusicherung.
    /// SABOTAGE: Ort und Uhrzeit aus `Terminagenda.Zweitzeile` entfernen -> rot.
    [Test]
    public void Die_Zweitzeile_nennt_Terminart_Kunde_Ort_und_Uhrzeit()
    {
        var cut = Seite(Bestand());
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        Assert.That(cut.FindAll("span.fs-agendazweit").First().TextContent.Trim(),
            Is.EqualTo("Straßenumzug · Schützenverein Grolland · Marktplatz · 19:00 Uhr"));
    }

    /// **Befund B13 der Modulpruefung.** Der Umschalter war nur in einer Richtung
    /// zugesichert - kein Test schaltete zurueck.
    /// SABOTAGE: `Umschalten` `Ansicht.Agenda` nicht mehr annehmen lassen -> rot.
    [Test]
    public void Der_Umschalter_fuehrt_auch_zurueck_in_die_Agenda()
    {
        var cut = Seite(Bestand());
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        cut.Find("button[data-wert='tabelle']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));

        cut.Find("button[data-wert='agenda']").Click();

        cut.WaitForState(() => cut.FindAll("a.fs-agendazeile").Count > 0);
        Assert.That(cut.Find("button[data-wert='agenda']").GetAttribute("aria-pressed"), Is.EqualTo("true"));
        Assert.That(cut.Find("button[data-wert='tabelle']").GetAttribute("aria-pressed"), Is.EqualTo("false"));
        Assert.That(cut.Markup, Does.Contain("Osterumzug"));
    }
    // -- Jahr und Ansicht ueberleben den Ausflug in einen Termin (Nutzer am 2026-09-20) --
    //
    // **Diese Seite geht einen eigenen Weg**, und das hat einen Grund: Jahr und
    // Ansichtsumschalter stehen im Seitenkopf, nicht in der Werkzeugleiste der Tabelle -
    // in der Agenda GIBT es gar keine Tabelle, die etwas merken koennte. Die Seite spricht
    // den Listenstandspeicher deshalb selbst an, unter einem EIGENEN Schluessel
    // ("termine-ansicht"); der Tabellenstand unter "termine" bleibt davon unberuehrt.
    //
    // Gemerkt werden ZWEI Werte in einem Feld, getrennt durch einen senkrechten Strich:
    // "2026|Tabelle". Wer aus der Tabellenansicht in einen Termin geht, soll nicht in der
    // Agenda landen.

    [Test]
    public void Das_gewaehlte_Jahr_wird_gemerkt()
    {
        var handler = Bestand();
        var speicher = new Bausteine.ListenstandspeicherFake();
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        var feld = cut.FindComponents<Fortissimo.Web.Bausteine.Auswahlfeld>()
            .Single(f => f.Instance.Name == "jahr");
        cut.InvokeAsync(() => feld.Instance.WertChanged.InvokeAsync(Jetzt - 1)).Wait();

        cut.WaitForAssertion(() =>
            Assert.That(speicher.Lade("termine-ansicht").Result.Vorauswahl,
                        Is.EqualTo($"{Jetzt - 1}|Agenda")));
    }

    [Test]
    public void Die_gewaehlte_Ansicht_wird_gemerkt()
    {
        var handler = Bestand();
        var speicher = new Bausteine.ListenstandspeicherFake();
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.Find("button[data-wert='tabelle']").Click();

        cut.WaitForAssertion(() =>
            Assert.That(speicher.Lade("termine-ansicht").Result.Vorauswahl,
                        Is.EqualTo($"{Jetzt}|Tabelle")));
    }

    /// Der Rueckweg, und zwar beides auf einmal: Die Seite geht in der TABELLENansicht auf
    /// und mit dem gemerkten Jahr.
    [Test]
    public void Der_gemerkte_Stand_stellt_Jahr_und_Ansicht_wieder_her()
    {
        var handler = Bestand();
        var speicher = new Bausteine.ListenstandspeicherFake();
        speicher.Setze("termine-ansicht",
            new Fortissimo.Web.Bausteine.Listenstand(Vorauswahl: $"{Jetzt - 1}|Tabelle"));
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);

        var cut = Seite(handler);

        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("button[data-wert='tabelle']").GetAttribute("aria-pressed"),
                        Is.EqualTo("true"), "die Tabellenansicht steht");
            // Die Gesamtliste ist geholt - in der Tabellenansicht ist sie der Inhalt.
            Assert.That(handler.Pfade.Any(p => p.EndsWith("/termine")), Is.True);
        });
    }

    /// "Prüfen" ist eine dritte Ansicht derselben Seite: Der Umschalter und "Neuer Termin" stehen
    /// in allen drei gleich da, und die Ansicht wird gemerkt - so landet "Zur Liste" aus einem
    /// Termin wieder in der Prüfliste statt in der Agenda.
    [Test]
    public void Die_Pruefansicht_hat_denselben_Kopf_und_wird_gemerkt()
    {
        var handler = Bestand();
        var speicher = new Bausteine.ListenstandspeicherFake();
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.Find("button[data-wert='pruefung']").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Altlast"));
            Assert.That(cut.Find("button[data-wert='pruefung']").GetAttribute("aria-pressed"), Is.EqualTo("true"));
            Assert.That(cut.FindAll("a").Any(a => a.GetAttribute("href") == "/termine/neu"), Is.True, "Neuer Termin bleibt");
            Assert.That(speicher.Lade("termine-ansicht").Result.Vorauswahl, Does.EndWith("|Pruefung"));
        });
    }

    /// Steht die Prüfansicht gemerkt, geht die Seite gleich dort auf.
    [Test]
    public void Eine_gemerkte_Pruefansicht_wird_wiederhergestellt()
    {
        var handler = Bestand();
        var speicher = new Bausteine.ListenstandspeicherFake();
        speicher.Setze("termine-ansicht", new Fortissimo.Web.Bausteine.Listenstand(Vorauswahl: $"{Jetzt}|Pruefung"));
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);

        var cut = Seite(handler);

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Altlast")));
    }

    /// Und aus der wiederhergestellten Tabellenansicht zurueck in die Agenda: Sie darf nicht
    /// leer sein. Beim gewoehnlichen Seitenaufbau holt `OnInitializedAsync` die Jahresliste;
    /// startet die Seite dagegen in der Tabelle, ist sie noch nie geholt worden.
    [Test]
    public void Aus_der_wiederhergestellten_Tabelle_zurueck_zeigt_die_Agenda_ihre_Termine()
    {
        var handler = Bestand();
        var speicher = new Bausteine.ListenstandspeicherFake();
        speicher.Setze("termine-ansicht",
            new Fortissimo.Web.Bausteine.Listenstand(Vorauswahl: $"{Jetzt}|Tabelle"));
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));

        cut.Find("button[data-wert='agenda']").Click();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Osterumzug")));
    }

    /// Ein unbrauchbarer Rest im Sitzungsspeicher darf die Seite nicht umreissen: Dann
    /// gelten die Vorbelegungen - laufendes Jahr, Agenda.
    [TestCase("Kaese")]
    [TestCase("|")]
    [TestCase("1900")]
    public void Ein_unbrauchbarer_gemerkter_Stand_wird_uebergangen(string gemerkt)
    {
        var handler = Bestand();
        var speicher = new Bausteine.ListenstandspeicherFake();
        speicher.Setze("termine-ansicht", new Fortissimo.Web.Bausteine.Listenstand(Vorauswahl: gemerkt));
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);

        var cut = Seite(handler);

        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("button[data-wert='agenda']").GetAttribute("aria-pressed"),
                        Is.EqualTo("true"));
            Assert.That(handler.Pfade.Last(p => p.Contains("termine?jahr=")),
                        Does.EndWith($"jahr={Jetzt}"));
        });
    }

    /// Der Stand der Seite und der Stand der TABELLE sind zwei Dinge und duerfen einander
    /// nicht ueberschreiben - sie liegen unter verschiedenen Schluesseln.
    [Test]
    public void Der_Seitenstand_ueberschreibt_den_Tabellenstand_nicht()
    {
        var handler = Bestand();
        var speicher = new Bausteine.ListenstandspeicherFake();
        speicher.Setze("termine", new Fortissimo.Web.Bausteine.Listenstand(Suche: "Herbst"));
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);
        var cut = Seite(handler);
        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));

        cut.Find("button[data-wert='tabelle']").Click();
        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));

        Assert.That(speicher.Lade("termine").Result.Suche, Is.EqualTo("Herbst"));
    }
    /// **Die beiden Haelften werden EINZELN beurteilt.** Hier ist das Jahr unbrauchbar (es
    /// steht nicht in der Jahresliste), die Ansicht aber sehr wohl - dann gilt die Ansicht
    /// und nur das Jahr faellt auf die Vorbelegung zurueck. Alles zu verwerfen, weil ein
    /// Teil nicht mehr passt, waere fuer den Benutzer die schlechtere Antwort.
    [Test]
    public void Ein_unbrauchbares_Jahr_kostet_nicht_auch_die_gemerkte_Ansicht()
    {
        var handler = Bestand();
        var speicher = new Bausteine.ListenstandspeicherFake();
        speicher.Setze("termine-ansicht", new Fortissimo.Web.Bausteine.Listenstand(Vorauswahl: "1998|Tabelle"));
        Services.AddSingleton<Fortissimo.Web.Bausteine.IListenstandspeicher>(speicher);

        var cut = Seite(handler);

        cut.WaitForState(() => cut.Markup.Contains("Herbstkonzert"));
        Assert.That(cut.Find("button[data-wert='tabelle']").GetAttribute("aria-pressed"),
                    Is.EqualTo("true"), "die gemerkte Ansicht gilt weiterhin");
    }

    /// <summary>The list shows the stored name of a deleted customer.</summary>
    [Test]
    public void Der_Name_eines_geloeschten_Kunden_steht_in_der_Agenda()
    {
        var handler = Bestand();
        handler.Jahrestermine[Jetzt] =
            [Agenda(1, "Osterumzug", Tag(Jetzt, 4, 5), kundeId: null) with { KundeName = "Gelöschter Verein" }];
        var cut = Seite(handler);

        cut.WaitForState(() => cut.Markup.Contains("Osterumzug"));
        Assert.That(cut.Markup, Does.Contain("Gelöschter Verein"));
    }
}
