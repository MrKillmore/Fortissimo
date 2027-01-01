using Microsoft.AspNetCore.Components;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Kundenpost;
using Fortissimo.Shared.Rechnungen;
using Fortissimo.Shared.Spielauftraege;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TerminAbrechnungTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<RechnungMitTerminDto> Rechnungen { get; set; } = [];
        public List<SpielauftragMitTerminDto> Spielauftraege { get; set; } = [];
        public DateianhangDto Anhang { get; set; } =
            new(77, "Rechnung-12.pdf", "application/pdf", 4096, "k/77", 2, null, DateTime.UnixEpoch,
                [new VerknuepfungZeileDto(770, "Kunde", 4)]);
        public MailentwurfDto Entwurf { get; set; } =
            new("buero@schuetzen.example", "Ihre Rechnung Nr. 12", "Sehr geehrte Damen und Herren,\n\n…");
        public string? EntwurfFehler { get; set; }

        /// Gesetzt heisst: Der EINZELabruf des Anhangs antwortet mit 404 - das PDF liegt in
        /// der Kundenakte und ist dort geloescht worden (Befund B4 der Modulpruefung). Der
        /// Download-Endpunkt bleibt unberuehrt; geprueft wird der Abruf der Beschreibung.
        public bool AnhangFehlt { get; set; }

        public List<string> Aufrufe { get; } = [];
        public List<string> Ruempfe { get; } = [];
        /// Ein anhaltbares Laden (Regel 8 aus 4c) - ohne das ist jeder Zwischenzustand
        /// unbeobachtbar, weil der Handler sofort antwortet.
        public TaskCompletionSource? Bremse { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.PathAndQuery;
            Aufrufe.Add($"{anfrage.Method} {pfad}");
            if (anfrage.Content is not null) Ruempfe.Add(await anfrage.Content.ReadAsStringAsync(ct));
            if (Bremse is not null) await Bremse.Task;

            if (pfad.EndsWith("/mailentwurf"))
                return EntwurfFehler is null
                    ? Ok(Entwurf)
                    : new HttpResponseMessage(HttpStatusCode.BadRequest)
                        { Content = new StringContent($$"""{"statusCode":400,"message":"{{EntwurfFehler}}"}""") };
            if (pfad.EndsWith("/senden")) return new HttpResponseMessage(HttpStatusCode.NoContent);
            if (anfrage.Method == HttpMethod.Post && pfad.EndsWith("/rechnung"))
            {
                Rechnungen = [MitTermin(Rechnung())];
                return new HttpResponseMessage(HttpStatusCode.Created) { Content = Json(Rechnung()) };
            }
            if (anfrage.Method == HttpMethod.Post && pfad.EndsWith("/spielauftrag"))
            {
                Spielauftraege = [MitTermin(Auftrag())];
                return new HttpResponseMessage(HttpStatusCode.Created) { Content = Json(Auftrag()) };
            }
            if (anfrage.Method == HttpMethod.Patch && pfad.Contains("/rechnungen/")) return Ok(Rechnung());
            if (anfrage.Method == HttpMethod.Patch && pfad.Contains("/spielauftraege/")) return Ok(Auftrag());
            if (pfad.EndsWith("/rechnungen")) return Ok(Rechnungen);
            if (pfad.EndsWith("/spielauftraege")) return Ok(Spielauftraege);
            if (pfad.Contains("/dateianhaenge/") && pfad.EndsWith("/download"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) };
            if (pfad.Contains("/dateianhaenge/"))
                return AnhangFehlt
                    ? new HttpResponseMessage(HttpStatusCode.NotFound)
                        { Content = new StringContent("""{"statusCode":404,"message":"Dateianhang 77 existiert nicht"}""") }
                    : Ok(Anhang);

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Ok<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = Json(inhalt) };

        private static HttpContent Json<T>(T inhalt) => JsonContent.Create(inhalt, options: JsonVertrag.Optionen);

        /// 500,00 EUR brutto, 7 % - die Steuer daraus HERAUSgerechnet ist 32,71 EUR
        /// (Steuer.AusBrutto: 50000 * 7 / 107 = 3271), das Entgelt also 467,29 EUR.
        /// Waere aufgeschlagen worden, stuenden hier 35,00 EUR.
        public static RechnungDto Rechnung() =>
            new(12, 7, "7001", 50000, 7, 3271, Zahlungsart.UEBERWEISUNG, RechnungStatus.OFFEN,
                DateTime.UnixEpoch, null, null, 77);

        public static SpielauftragDto Auftrag() =>
            new(31, 7, SpielauftragStatus.VERSENDET, DateTime.UnixEpoch,
                new DateTime(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc), "buero@schuetzen.example", 77);

        private static RechnungMitTerminDto MitTermin(RechnungDto r) =>
            new(r.Id, r.TerminId, r.Rechnungsnummer, r.BruttoCent, r.SteuersatzProzent, r.SteuerbetragCent, r.Zahlungsart,
                r.Status, r.CreatedAt, r.VersendetAm, r.VersendetAn, r.DateianhangId,
                new RechnungTerminInfoDto(7, "Osterumzug"));

        private static SpielauftragMitTerminDto MitTermin(SpielauftragDto s) =>
            new(s.Id, s.TerminId, s.Status, s.CreatedAt, s.VersendetAm, s.VersendetAn, s.DateianhangId,
                new SpielauftragTerminInfoDto(7, "Osterumzug"));
    }

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Abschnitt<T>(ApiHandler handler)
        where T : Microsoft.AspNetCore.Components.IComponent
    {
        Services.AddSingleton(ApiMit(handler));
        return Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudDialogProvider>(1);
            builder.CloseComponent();
            builder.OpenComponent<T>(2);
            builder.AddComponentParameter(3, "TerminId", 7);
            builder.CloseComponent();
        });
    }

    private static ApiHandler MitRechnung()
    {
        var handler = new ApiHandler();
        handler.Rechnungen =
        [
            // Die Rechnung eines ANDEREN Termins steht zuerst - so prueft der Test, dass die
            // Seite wirklich nach TerminId sucht und nicht die erste nimmt (Fixture-Regel,
            // sinngemaess auf eine Liste angewandt).
            new(99, 4, "4001", 12000, 7, 785, null, RechnungStatus.STORNIERT, DateTime.UnixEpoch, null, null, null,
                new RechnungTerminInfoDto(4, "Fremdtermin")),
            // **Fixture-Regel**: BEZAHLT ist der MITTLERE der drei Rechnungszustaende
            // (Vorgangsdarstellung.AlleRechnung: OFFEN, BEZAHLT, STORNIERT), UEBERWEISUNG
            // die zweite von zwei Zahlungsarten. Stuende hier OFFEN - der erste Wert der
            // Aufzaehlung und zugleich der Standardwert des Typs -, duerfte die Aufloesung
            // den Wert ignorieren, und `Die_Rechnungszeile_...` saehe es nicht.
            new(12, 7, "7001", 50000, 7, 3271, Zahlungsart.UEBERWEISUNG, RechnungStatus.BEZAHLT, DateTime.UnixEpoch,
                null, null, 77, new RechnungTerminInfoDto(7, "Osterumzug")),
        ];
        return handler;
    }

    // -- Rechnung ------------------------------------------------------------------------

    /// Die Steuer ist HERAUSgerechnet, nicht aufgeschlagen: 500,00 EUR brutto bei 7 % sind
    /// 467,29 EUR Entgelt plus 32,71 EUR Steuer. Bei einem Aufschlag stuenden hier 535,00.
    /// Die Oberflaeche rechnet dabei NUR die Differenz brutto minus Steuerbetrag - beide
    /// Zahlen kommen vom Server. Es wird hier nichts gerundet.
    [Test]
    public void Die_Rechnungszeile_weist_Netto_und_Steuer_getrennt_aus()
    {
        var cut = Abschnitt<TerminRechnung>(MitRechnung());
        cut.WaitForState(() => cut.Markup.Contains("Rechnung Nr."));

        Assert.That(cut.Markup, Does.Contain("Rechnung Nr. 12"));
        Assert.That(cut.Markup, Does.Contain("500,00"));
        Assert.That(cut.Markup, Does.Contain("467,29"));
        Assert.That(cut.Markup, Does.Contain("32,71"));
        // **Den ganzen Halbsatz zusichern, nicht die Ziffer 7** (Befund S1-9): Die 7 steht
        // ohnehin in "467,29", in "32,71" und in der Anhang-Id 77 - `Does.Contain("7")`
        // waere immer wahr. Nebenbei sichert diese Fassung zu, dass das Wort
        // "Umsatzsteuer" im Normalfall ueberhaupt erscheint; sonst verloere der
        // Nachbartest `Ohne_Steuersatz_steht_keine_Aufschluesselung` stillschweigend
        // seinen Sinn, sobald die Beschriftung zu "MwSt." wuerde.
        Assert.That(cut.Markup, Does.Contain("7 % Umsatzsteuer"));
        // Nicht die Rechnung des Fremdtermins.
        Assert.That(cut.Markup, Does.Not.Contain("120,00"));
        // Und der gelesene Status steht wirklich im Feld - ohne diese Zeile duerfte die
        // Aufloesung den Wert ignorieren (Fixture-Regel, siehe `MitRechnung`).
        Assert.That(cut.Find("input[name='rechnung-status']").GetAttribute("value"), Is.EqualTo("Bezahlt"));
        Assert.That(cut.Find("input[name='rechnung-zahlungsart']").GetAttribute("value"),
            Is.EqualTo("Überweisung"));
    }

    /// Kleinunternehmer: Satz 0 - dann steht nur der Betrag da, ohne Aufschluesselung
    /// (wortgleich zur Vorlage, `steuersatzProzent > 0`).
    [Test]
    public void Ohne_Steuersatz_steht_keine_Aufschluesselung()
    {
        var handler = new ApiHandler
        {
            Rechnungen = [new(12, 7, "7001", 50000, 0, 0, null, RechnungStatus.OFFEN, DateTime.UnixEpoch,
                null, null, 77, new RechnungTerminInfoDto(7, "Osterumzug"))],
        };
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.Markup.Contains("Rechnung Nr."));

        Assert.That(cut.Markup, Does.Contain("500,00"));
        Assert.That(cut.Markup, Does.Not.Contain("Umsatzsteuer"));
    }

    /// ABWESENHEITSZUSICHERUNG - vor der Umsetzung schon gruen. SABOTAGE PFLICHT
    /// (Befund S1-13): Den `@if (rechnung is not { } r)`-Zweig umdrehen, sodass die
    /// Betragszeile und die Knoepfe auch ohne Rechnung rendern -> dieser Test muss rot
    /// werden. Eine Kundenpost ohne Rechnung waere ein Versand ins Leere.
    [Test]
    public void Ohne_Rechnung_steht_nur_der_Erzeugen_Knopf()
    {
        var cut = Abschnitt<TerminRechnung>(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("button.fs-rechnung-erzeugen").Count > 0);

        Assert.That(cut.Markup, Does.Not.Contain("Rechnung Nr."));
        Assert.That(cut.FindAll("button.fs-kundenpost"), Is.Empty);
        Assert.That(cut.FindAll("button.fs-pdf-download"), Is.Empty);
    }

    [Test]
    public void Erzeugt_eine_Rechnung()
    {
        var handler = new ApiHandler();
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.FindAll("button.fs-rechnung-erzeugen").Count > 0);

        cut.Find("button.fs-rechnung-erzeugen").Click();
        cut.WaitForState(() => cut.Markup.Contains("Rechnung Nr."));

        Assert.That(handler.Aufrufe, Does.Contain("POST /api/termine/7/rechnung"));
        Assert.That(Services.GetRequiredService<ISnackbar>().ShownSnackbars.Select(s => s.Message?.ToString()),
            Does.Contain("Rechnung erzeugt."));
    }

    /// Die Klartextmeldung des Servers wird DURCHGEREICHT, nicht durch ein allgemeines
    /// "hat nicht geklappt" ersetzt - sie nennt den Grund (kein Preis, kein Kunde, schon
    /// vorhanden), und der ist handlungsleitend.
    [Test]
    public void Eine_Servermeldung_beim_Erzeugen_wird_durchgereicht()
    {
        var handler = new AblehnenderHandler("Termin hat keinen Kunden zugeordnet");
        Services.AddSingleton(ApiMit(handler));
        var cut = Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<TerminRechnung>(1);
            builder.AddComponentParameter(2, nameof(TerminRechnung.TerminId), 7);
            builder.CloseComponent();
        });
        cut.WaitForState(() => cut.FindAll("button.fs-rechnung-erzeugen").Count > 0);

        cut.Find("button.fs-rechnung-erzeugen").Click();
        cut.WaitForState(() => Services.GetRequiredService<ISnackbar>().ShownSnackbars.Any());

        Assert.That(Services.GetRequiredService<ISnackbar>().ShownSnackbars.First().Message?.ToString(),
            Is.EqualTo("Termin hat keinen Kunden zugeordnet"));
    }

    private sealed class AblehnenderHandler(string meldung) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            if (anfrage.Method == HttpMethod.Post)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
                    { Content = new StringContent($$"""{"statusCode":400,"message":"{{meldung}}"}""") });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = JsonContent.Create(new List<RechnungMitTerminDto>(), options: JsonVertrag.Optionen) });
        }
    }

    [Test]
    public void Der_Status_geht_als_PATCH_hinaus()
    {
        var handler = MitRechnung();
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.Markup.Contains("Rechnung Nr."));

        cut.Find("input[name='rechnung-status']").Input("Storniert");
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);
        cut.FindAll("div.mud-list-item").First().Click();

        cut.WaitForState(() => handler.Aufrufe.Any(a => a.StartsWith("PATCH /api/rechnungen/")));
        Assert.That(handler.Aufrufe, Does.Contain("PATCH /api/rechnungen/12"));
        Assert.That(handler.Ruempfe, Does.Contain("""{"status":"STORNIERT"}"""));
    }

    [Test]
    public void Die_Zahlungsart_geht_als_PATCH_hinaus()
    {
        var handler = MitRechnung();
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.Markup.Contains("Rechnung Nr."));

        cut.Find("input[name='rechnung-zahlungsart']").Input("Bar");
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);
        cut.FindAll("div.mud-list-item").First().Click();

        cut.WaitForState(() => handler.Aufrufe.Any(a => a.StartsWith("PATCH /api/rechnungen/")));
        Assert.That(handler.Ruempfe, Does.Contain("""{"zahlungsart":"BAR"}"""));
    }

    /// Ein geleertes Auswahlfeld darf die Zahlungsart NICHT loeschen: Die Vorlage bietet
    /// das Leeren gar nicht an (`<option value="" disabled>`), und ein versehentlich
    /// geloeschter Wert waere hier eine stille Aenderung an einem Buchungsbeleg.
    ///
    /// **`.Input(" ")`, nicht `.Change("")`** - gemessen am 2026-09-12 (Befund S1-10):
    /// Das Eingabefeld eines `MudAutocomplete` hat `oninput`, `onfocus`, `onblur`,
    /// `onkeydown` und `onkeyup`, aber **keinen `onchange`-Handler**; `.Change("")` wirft
    /// `MissingEventHandlerException` und der Test waere ein falsches Rot. Beim
    /// `MudDatePicker` ist es genau umgekehrt.
    ///
    /// ABWESENHEITSZUSICHERUNG. SABOTAGE PFLICHT: die `null`-Pruefung in
    /// `ZahlungsartGewaehlt` entfernen -> dieser Test muss rot werden. **Die Sabotage wird
    /// hier gefahren, nicht erst in Schritt 10** - sie ist der einzige Nachweis, dass die
    /// Zusicherung ueberhaupt etwas sieht.
    [Test]
    public void Ein_geleertes_Zahlungsartfeld_loescht_nichts()
    {
        var handler = MitRechnung();
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.Markup.Contains("Rechnung Nr."));

        cut.Find("input[name='rechnung-zahlungsart']").Input(" ");

        // Auf einen beobachtbaren Zustand warten, statt synchron gleich zu pruefen: Ein
        // asynchron abgesetzter PATCH kaeme sonst erst NACH der Zusicherung. Die Klappliste
        // oeffnet sich beim Leeren und bietet alle Eintraege an - darauf laesst sich warten.
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);

        Assert.That(handler.Aufrufe.Any(a => a.StartsWith("PATCH")), Is.False);
        // Und der Wert steht unveraendert da.
        Assert.That(handler.Ruempfe.Any(r => r.Contains("zahlungsart")), Is.False);
    }

    [Test]
    public void Zeigt_wann_und_an_wen_versendet_wurde()
    {
        var handler = new ApiHandler
        {
            Rechnungen = [new(12, 7, "7001", 50000, 7, 3271, null, RechnungStatus.OFFEN, DateTime.UnixEpoch,
                new DateTime(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc), "buero@schuetzen.example", 77,
                new RechnungTerminInfoDto(7, "Osterumzug"))],
        };
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.Markup.Contains("Rechnung Nr."));

        // Ein ZEITSTEMPEL, kein Kalendertag - er wird nach Europe/Berlin umgerechnet
        // (Anzeige.Zeitpunkt). Unter America/New_York bliebe es derselbe Tag, weil die
        // Umrechnung von UTC nach Berlin immer VORWAERTS geht.
        Assert.That(cut.Markup, Does.Contain("02.03.2026"));
        Assert.That(cut.Markup, Does.Contain("buero@schuetzen.example"));
    }

    // -- Spielauftrag --------------------------------------------------------------------

    [Test]
    public void Zeigt_den_Spielauftrag_des_Termins()
    {
        var handler = new ApiHandler
        {
            Spielauftraege =
            [
                new(98, 4, SpielauftragStatus.ERSTELLT, DateTime.UnixEpoch, null, null, null,
                    new SpielauftragTerminInfoDto(4, "Fremdtermin")),
                new(31, 7, SpielauftragStatus.VERSENDET, DateTime.UnixEpoch,
                    new DateTime(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc), "buero@schuetzen.example", 77,
                    new SpielauftragTerminInfoDto(7, "Osterumzug")),
            ],
        };
        var cut = Abschnitt<TerminSpielauftrag>(handler);
        cut.WaitForState(() => cut.FindAll("input[name='spielauftrag-status']").Count > 0);

        Assert.That(cut.Find("input[name='spielauftrag-status']").GetAttribute("value"), Is.EqualTo("Versendet"));
    }

    /// **Befund B3 der Modulpruefung**: Der Rumpf von `TerminSpielauftrag.Erzeugen` liess
    /// sich durch ein `await Task.CompletedTask` ersetzen - der Knopf rief nichts mehr auf
    /// und meldete nichts mehr -, und alle 590 Tests blieben gruen. Die Rechnung hatte ihren
    /// Gegenpart (`Erzeugt_eine_Rechnung`), der Spielauftrag keinen. Bei einem kostenlosen
    /// Auftritt ist dieser Knopf der EINZIGE Inhalt des Abrechnungsreiters - dann waere der
    /// ganze Reiter tot.
    [Test]
    public void Erzeugt_einen_Spielauftrag()
    {
        var handler = new ApiHandler();
        var cut = Abschnitt<TerminSpielauftrag>(handler);
        cut.WaitForState(() => cut.FindAll("button.fs-spielauftrag-erzeugen").Count > 0);

        cut.Find("button.fs-spielauftrag-erzeugen").Click();
        // Danach ist der Erzeugen-Knopf fort und der Abschnitt zeigt den Auftrag selbst -
        // der Handler laesst `Spielauftraege` wachsen, das `Laden()` danach findet ihn.
        cut.WaitForState(() => cut.FindAll("input[name='spielauftrag-status']").Count > 0);

        Assert.That(handler.Aufrufe, Does.Contain("POST /api/termine/7/spielauftrag"));
        Assert.That(Services.GetRequiredService<ISnackbar>().ShownSnackbars.Select(s => s.Message?.ToString()),
            Does.Contain("Spielauftrag erzeugt."));
        Assert.That(cut.Find("input[name='spielauftrag-status']").GetAttribute("value"), Is.EqualTo("Versendet"));
        Assert.That(cut.FindAll("button.fs-spielauftrag-erzeugen"), Is.Empty);
    }

    [Test]
    public void Der_Spielauftragsstatus_geht_als_PATCH_hinaus()
    {
        var handler = new ApiHandler
        {
            Spielauftraege = [new(31, 7, SpielauftragStatus.ERSTELLT, DateTime.UnixEpoch, null, null, 77,
                new SpielauftragTerminInfoDto(7, "Osterumzug"))],
        };
        var cut = Abschnitt<TerminSpielauftrag>(handler);
        cut.WaitForState(() => cut.FindAll("input[name='spielauftrag-status']").Count > 0);

        cut.Find("input[name='spielauftrag-status']").Input("Unter");
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);
        cut.FindAll("div.mud-list-item").First().Click();

        cut.WaitForState(() => handler.Aufrufe.Any(a => a.StartsWith("PATCH /api/spielauftraege/")));
        // Der ganze Pfad, nicht nur sein Anfang (Befund B2): Die Id gehoert zu DIESEM Auftrag.
        Assert.That(handler.Aufrufe, Does.Contain("PATCH /api/spielauftraege/31"));
        Assert.That(handler.Ruempfe, Does.Contain("""{"status":"UNTERSCHRIEBEN"}"""));
    }

    // -- PDF und Kundenpost --------------------------------------------------------------

    /// Das PDF wird HERUNTERGELADEN, nicht angezeigt - die Vorschau ist benannt nach 4e
    /// vertagt (siehe "Was 4d ausdruecklich NICHT baut", Punkt 1). Dieser Test haelt fest,
    /// dass der Download wirklich geht; **er ist zugleich die Stelle, an der spaeter die
    /// Vorschau dazukommt.**
    [Test]
    public void Das_PDF_laesst_sich_herunterladen()
    {
        var handler = MitRechnung();
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.FindAll("button.fs-pdf-download").Count > 0);

        cut.Find("button.fs-pdf-download").Click();
        cut.WaitForState(() => handler.Aufrufe.Any(a => a.Contains("/dateianhaenge/77/download")));

        Assert.That(handler.Aufrufe, Does.Contain("GET /api/dateianhaenge/77/download"));
        // Und vorher wurde der Anhang unter der Id geholt, die die Rechnung nennt - das PDF
        // liegt in der Kundenakte und ist ueber keine Liste am Termin zu finden.
        Assert.That(handler.Aufrufe, Does.Contain("GET /api/dateianhaenge/77"));
    }

    /// ABWESENHEITSZUSICHERUNG - vor der Umsetzung schon gruen. SABOTAGE PFLICHT: die
    /// Bedingung `anhang is not null` entfernen -> dieser Test muss rot werden.
    [Test]
    public void Ohne_PDF_gibt_es_weder_Download_noch_Kundenpost()
    {
        var handler = new ApiHandler
        {
            Rechnungen = [new(12, 7, "7001", 50000, 7, 3271, null, RechnungStatus.OFFEN, DateTime.UnixEpoch,
                null, null, null, new RechnungTerminInfoDto(7, "Osterumzug"))],
        };
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.Markup.Contains("Rechnung Nr."));

        Assert.That(cut.FindAll("button.fs-pdf-download"), Is.Empty);
        Assert.That(cut.FindAll("button.fs-kundenpost"), Is.Empty);
    }

    /// **Befund B4 der Modulpruefung**: Bis dahin stand `Api.Dateianhang(id)` INNERHALB von
    /// `Ladehelfer.Fehlermeldung`. Ein einziges geloeschtes PDF ersetzte damit den ganzen
    /// Abschnitt durch `<div role="alert">` - Status und Zahlungsart waren unerreichbar, die
    /// Rechnung liess sich nicht mehr auf "Bezahlt" setzen, obwohl mit ihr alles in Ordnung
    /// war. Der Ausloeser ist alltaeglich: Das PDF liegt in der KUNDENakte, deren
    /// Dateien-Reiter das Loeschen anbietet.
    ///
    /// Jetzt wie die Vorlage: Die Knoepfe verschwinden, an ihrer Stelle steht ein Hinweis,
    /// und der Rest bleibt bedienbar.
    /// SABOTAGE PFLICHT: den Anhangabruf zurueck in `Fehlermeldung` ziehen -> rot.
    [Test]
    public void Ein_fehlender_Anhang_laesst_die_Rechnung_bedienbar()
    {
        var handler = MitRechnung();
        handler.AnhangFehlt = true;
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.Markup.Contains("Rechnung Nr."));

        // Kein Alert ueber allem - der Abschnitt steht vollstaendig da.
        Assert.That(cut.FindAll("[role='alert']"), Is.Empty);
        Assert.That(cut.Find("input[name='rechnung-status']").GetAttribute("value"), Is.EqualTo("Bezahlt"));
        Assert.That(cut.Find("input[name='rechnung-zahlungsart']").GetAttribute("value"),
            Is.EqualTo("Überweisung"));
        Assert.That(cut.Markup, Does.Contain("500,00"));

        // Nur die beiden Knoepfe sind fort, und der Grund steht an ihrer Stelle.
        Assert.That(cut.FindAll("button.fs-pdf-download"), Is.Empty);
        Assert.That(cut.FindAll("button.fs-kundenpost"), Is.Empty);
        Assert.That(cut.Find("p.fs-anhang-fehlt").TextContent.Trim(),
            Is.EqualTo("Die PDF-Datei ist nicht mehr vorhanden."));

        // Und der Status laesst sich wirklich noch aendern - das ist der Punkt.
        cut.Find("input[name='rechnung-status']").Input("Storniert");
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);
        cut.Find("div.mud-list-item").Click();

        cut.WaitForState(() => handler.Aufrufe.Any(a => a.StartsWith("PATCH /api/rechnungen/")));
        Assert.That(handler.Aufrufe, Does.Contain("PATCH /api/rechnungen/12"));
    }

    /// Dasselbe fuer den Spielauftrag - dort ist der Statuswechsel die einzige Handlung des
    /// Abschnitts, ein Ausfall haette ihn also ganz stillgelegt.
    [Test]
    public void Ein_fehlender_Anhang_laesst_den_Spielauftrag_bedienbar()
    {
        var handler = new ApiHandler
        {
            AnhangFehlt = true,
            Spielauftraege = [new(31, 7, SpielauftragStatus.ERSTELLT, DateTime.UnixEpoch, null, null, 77,
                new SpielauftragTerminInfoDto(7, "Osterumzug"))],
        };
        var cut = Abschnitt<TerminSpielauftrag>(handler);
        cut.WaitForState(() => cut.FindAll("input[name='spielauftrag-status']").Count > 0);

        Assert.That(cut.FindAll("[role='alert']"), Is.Empty);
        Assert.That(cut.FindAll("button.fs-pdf-download"), Is.Empty);
        Assert.That(cut.Find("p.fs-anhang-fehlt").TextContent.Trim(),
            Is.EqualTo("Die PDF-Datei ist nicht mehr vorhanden."));

        cut.Find("input[name='spielauftrag-status']").Input("Unter");
        cut.WaitForState(() => cut.FindAll("div.mud-list-item").Count > 0);
        cut.Find("div.mud-list-item").Click();

        cut.WaitForState(() => handler.Aufrufe.Any(a => a.StartsWith("PATCH /api/spielauftraege/")));
        Assert.That(handler.Aufrufe, Does.Contain("PATCH /api/spielauftraege/31"));
    }

    /// ABWESENHEITSZUSICHERUNG zum Gegenstueck oben: Traegt die Rechnung GAR KEINE
    /// `DateianhangId`, fehlt nichts - dann steht auch kein Hinweis da, nur die Knoepfe sind
    /// fort. SABOTAGE PFLICHT: `anhangFehlt` unbedingt auf true setzen -> rot.
    [Test]
    public void Ohne_PDF_steht_kein_Hinweis_auf_eine_fehlende_Datei()
    {
        var handler = new ApiHandler
        {
            Rechnungen = [new(12, 7, "7001", 50000, 7, 3271, null, RechnungStatus.OFFEN, DateTime.UnixEpoch,
                null, null, null, new RechnungTerminInfoDto(7, "Osterumzug"))],
        };
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.Markup.Contains("Rechnung Nr."));

        Assert.That(cut.FindAll("p.fs-anhang-fehlt"), Is.Empty);
        Assert.That(handler.Aufrufe.Any(a => a.Contains("/dateianhaenge/")), Is.False);
    }

    /// **Seit dem 2026-09-15 fuehrt der Knopf auf eine Seite** statt einen Dialog zu
    /// oeffnen (Vorgabe: alle Formulare sind Einzelseiten). Der Entwurf wird deshalb nicht
    /// mehr vorab geladen - das tut die Zielseite selbst.
    ///
    /// **Sechs Tests sind an dieser Stelle entfallen**: Sie prueften den Ladezustand des
    /// Knopfes zwischen Klick und Dialog, das Ausbleiben des Dialogs bei fehlgeschlagenem
    /// Entwurf und den Dialoginhalt selbst. Was davon bleibt, steht jetzt zweigeteilt da:
    /// der Weg hier, der Formularinhalt in `KundenpostFormularTests`.
    [Test]
    public void Der_Knopf_fuehrt_auf_die_Kundenpost_Seite()
    {
        var handler = MitRechnung();
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.FindAll("button.fs-kundenpost").Count > 0);

        cut.Find("button.fs-kundenpost").Click();

        var navigation = (Bunit.TestDoubles.BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.EndWith("/termine/7/kundenpost/rechnung/12"));
    }

    /// Dieselbe Zusicherung fuer den Spielauftrag: Der Pfad traegt seine eigene Art, sonst
    /// ginge die Post an den falschen Endpunkt.
    [Test]
    public void Aus_dem_Spielauftrag_heraus_fuehrt_der_Knopf_auf_den_Spielauftrags_Pfad()
    {
        var handler = new ApiHandler
        {
            Spielauftraege =
            [
                new(31, 7, SpielauftragStatus.VERSENDET, DateTime.UnixEpoch,
                    new DateTime(2026, 3, 2, 9, 0, 0, DateTimeKind.Utc), "buero@schuetzen.example", 77,
                    new SpielauftragTerminInfoDto(7, "Osterumzug")),
            ],
        };
        var cut = Abschnitt<TerminSpielauftrag>(handler);
        cut.WaitForState(() => cut.FindAll("button.fs-kundenpost").Count > 0);

        cut.Find("button.fs-kundenpost").Click();

        var navigation = (Bunit.TestDoubles.BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.Contain("/kundenpost/spielauftrag/"));
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));
        var cut = Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<TerminRechnung>(1);
            builder.AddComponentParameter(2, nameof(TerminRechnung.TerminId), 7);
            builder.CloseComponent();
        });

        cut.WaitForState(() => cut.FindAll("[role='alert']").Count > 0);
        Assert.That(cut.Find("[role='alert']").TextContent, Is.Not.Empty);
    }

    // -- Vorschau (Teilplan 4e) ----------------------------------------------------------

    /// Die Schuld 4d->4e: Teilplan 4d baute nur das Herunterladen, weil der VorschauDialog
    /// noch fehlte. Jetzt stehen beide Knoepfe da, wie in der Vorlage (RechnungSection.tsx).
    [Test]
    public void Die_Rechnung_bietet_Anzeigen_und_Herunterladen_an()
    {
        var handler = MitRechnung();
        var modul = JSInterop.SetupModule("./dateien.js");
        modul.Setup<string>("objektadresse", _ => true).SetResult("blob:http://x/7");
        modul.SetupVoid("gibFrei", _ => true).SetVoidResult();
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.FindAll("button.fs-pdf-anzeigen").Count == 1);

        cut.Find("button.fs-pdf-anzeigen").Click();

        cut.WaitForState(() => cut.FindAll("iframe").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("iframe").GetAttribute("src"), Is.EqualTo("blob:http://x/7"));
            // Pfadzusicherung: die Id, die die Rechnung nennt - nicht irgendeine.
            Assert.That(handler.Aufrufe, Does.Contain("GET /api/dateianhaenge/77/download"));
            Assert.That(cut.FindAll("button.fs-pdf-download"), Has.Count.EqualTo(1),
                "Der Download-Knopf bleibt neben dem Anzeigen-Knopf stehen.");
        });
    }

    /// Wortgleich zum Test darueber, nur fuer den Spielauftrag - dieselbe Schuld, dasselbe
    /// PDF, dieselben zwei Knoepfe.
    [Test]
    public void Der_Spielauftrag_bietet_Anzeigen_und_Herunterladen_an()
    {
        var handler = new ApiHandler
        {
            Spielauftraege = [new(31, 7, SpielauftragStatus.ERSTELLT, DateTime.UnixEpoch, null, null, 77,
                new SpielauftragTerminInfoDto(7, "Osterumzug"))],
        };
        var modul = JSInterop.SetupModule("./dateien.js");
        modul.Setup<string>("objektadresse", _ => true).SetResult("blob:http://x/7");
        modul.SetupVoid("gibFrei", _ => true).SetVoidResult();
        var cut = Abschnitt<TerminSpielauftrag>(handler);
        cut.WaitForState(() => cut.FindAll("button.fs-pdf-anzeigen").Count == 1);

        cut.Find("button.fs-pdf-anzeigen").Click();

        cut.WaitForState(() => cut.FindAll("iframe").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("iframe").GetAttribute("src"), Is.EqualTo("blob:http://x/7"));
            Assert.That(handler.Aufrufe, Does.Contain("GET /api/dateianhaenge/77/download"));
            Assert.That(cut.FindAll("button.fs-pdf-download"), Has.Count.EqualTo(1),
                "Der Download-Knopf bleibt neben dem Anzeigen-Knopf stehen.");
        });
    }

    /// ABWESENHEITSZUSICHERUNG - vor der Umsetzung schon gruen. SABOTAGE PFLICHT: den
    /// Anzeigen-Knopf aus dem `@if (anhang is { } a)` herausziehen -> rot. Ohne PDF gibt es
    /// nichts anzuzeigen, und ein Knopf, der ein leeres Fenster oeffnet, ist schlechter als
    /// keiner.
    [Test]
    public void Ohne_Anhang_gibt_es_keinen_Anzeigen_Knopf()
    {
        var handler = new ApiHandler
        {
            Rechnungen = [new(12, 7, "7001", 50000, 7, 3271, null, RechnungStatus.OFFEN, DateTime.UnixEpoch,
                null, null, null, new RechnungTerminInfoDto(7, "Osterumzug"))],
        };
        var cut = Abschnitt<TerminRechnung>(handler);
        cut.WaitForState(() => cut.FindAll("div.mud-select").Count > 0);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("button.fs-pdf-anzeigen"), Is.Empty);
            Assert.That(cut.FindAll("button.fs-pdf-download"), Is.Empty);
        });
    }

    /// <summary>Without a customer the question must not promise a new document.</summary>
    [Test]
    public void Ohne_Kunde_verspricht_die_Rueckfrage_keine_neue_Rechnung()
    {
        Services.AddSingleton(ApiMit(MitRechnung()));
        var cut = Render(b =>
        {
            b.OpenComponent<MudPopoverProvider>(0);
            b.CloseComponent();
            b.OpenComponent<MudDialogProvider>(1);
            b.CloseComponent();
            b.OpenComponent<TerminRechnung>(2);
            b.AddComponentParameter(3, nameof(TerminRechnung.TerminId), 7);
            b.AddComponentParameter(4, nameof(TerminRechnung.OhneKunde), true);
            b.CloseComponent();
        });
        cut.WaitForState(() => cut.Markup.Contains("Rechnung Nr."));

        cut.FindAll("button").Single(k => k.TextContent.Contains("Rechnung löschen")).Click();

        cut.WaitForState(() => cut.FindAll(".mud-dialog").Count == 1);
        Assert.That(cut.Find(".mud-dialog").TextContent, Does.Contain("lässt sich keine neue Rechnung erzeugen"));
    }
}
