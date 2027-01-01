using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Optionen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Shared.Vereinsdaten;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class OptionenSeiteTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];
        public HashSet<string> Fallen { get; } = [];
        public VereinsdatenDto Daten { get; set; } = Vereinsdatensatz();
        public List<string> Fehlend { get; set; } = [];
        public List<int> Jahre { get; set; } = [5, 10, 25, 50];
        public List<DruckvorlageDto> Vorlagen { get; set; } =
        [
            // Die SPIELAUFTRAG-Vorlage ist noch nie gespeichert worden: Id 0, leere Texte.
            new(0, Dokumentart.SPIELAUFTRAG, null, null, null, null),
            new(31, Dokumentart.RECHNUNG, "Fuer unseren Auftritt berechnen wir:", "Zahlbar in 14 Tagen.",
                "Rechnung: {termin}", "{anrede}\n\nanbei die Rechnung.\n\n{verein}"),
        ];
        public (HttpStatusCode Stand, string Meldung)? PatchFehler { get; set; }

        /// Ein anhaltbares PATCH: Ohne das ist der Zwischenzustand waehrend des Speicherns
        /// (gesperrter Knopf, "Wird gespeichert…") unbeobachtbar, und die Zusicherung
        /// darauf waere in beide Richtungen gruen (Regel 2 der Testbasis).
        public TaskCompletionSource? PatchHaelt { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            var pfad = a.RequestUri!.PathAndQuery;
            var rumpf = a.Content is null ? "" : await a.Content.ReadAsStringAsync(ct);
            Anfragen.Add((a.Method, pfad, rumpf));
            if (Fallen.Any(f => pfad.Contains(f))) throw new HttpRequestException("Verbindung fehlgeschlagen");

            if (pfad.EndsWith("/optionen"))
            {
                if (a.Method == HttpMethod.Patch)
                    Jahre = System.Text.Json.JsonSerializer.Deserialize<UpdateOptionenDto>(rumpf, JsonVertrag.Optionen)!.Jubilaeumsjahre!;
                return Antwort(new OptionenDto(Jahre));
            }
            if (pfad.Contains("/dateianhaenge"))
                return Antwort(new List<DateianhangDto> { new(3, "Satzung.pdf", "application/pdf", 10, "k", 1, 1, DateTime.UtcNow, []) });
            if (pfad.Contains("/stammdaten/")) return Antwort(new List<StammdatenWertDto>());
            if (a.Method == HttpMethod.Patch)
            {
                if (PatchHaelt is { } halt) await halt.Task;
                if (PatchFehler is { } f)
                    return new HttpResponseMessage(f.Stand)
                    {
                        Content = JsonContent.Create(
                            new { statusCode = (int)f.Stand, message = f.Meldung, error = "Forbidden" },
                            options: JsonVertrag.Optionen),
                    };
                if (pfad.Contains("/druckvorlagen/"))
                {
                    // Die Dokumentart aus dem PFAD, nicht fest RECHNUNG: Sonst legte die
                    // Attrappe beim Speichern des Spielauftrags eine Rechnungsvorlage in
                    // dessen Karte, und der Test spielte den Fehler nicht nach, den er
                    // ausschliessen soll (Befund B-2).
                    var art = Enum.Parse<Dokumentart>(pfad[(pfad.LastIndexOf('/') + 1)..]);
                    return Antwort(new DruckvorlageDto(31, art, "neu", "neu", "neuer Betreff", "neuer Mailtext"));
                }
                return Antwort(Daten);
            }
            if (pfad.EndsWith("/pflichtangaben")) return Antwort(new PflichtangabenAntwort(Fehlend));
            if (pfad.EndsWith("/druckvorlagen")) return Antwort(Vorlagen);
            return Antwort(Daten);
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    /// Fixture-Regel: Id 9 (nicht 1), JEDES Feld gesetzt und keines auf dem Standardwert
    /// seines Typs, `Kleinunternehmer = true` (nicht false), `UmsatzsteuerProzent = 7`
    /// (nicht 0). Nur so faellt auf, wenn ein Feld nicht vorbelegt oder nicht gesendet wird.
    private static VereinsdatenDto Vereinsdatensatz() => new(
        9, "Spielmannszug Musterstadt", "Hauptstrasse 3", "12345", "Musterstadt", "0123 111111",
        "vorstand@example.org", "https://example.org", "60/123/45678", "DE123456789",
        true, 7, "Sparkasse Musterstadt", "DE02120300000000202051", "BRLADE21BRS",
        "Hans Meier, 1. Vorsitzender", "Wir spielen seit 1925.", 44,
        new DateTime(2026, 1, 5, 8, 0, 0, DateTimeKind.Utc));

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(ApiHandler handler, bool admin = true, string register = "Vereinsdaten")
    {
        Services.AddSingleton(ApiMit(handler));
        // `RollenFake` steht seit Teilplan 4a in tests/Fortissimo.Web.Tests/RollenFake.cs -
        // dieselbe Attrappe, die VerwaltungsWacheTests und VerwaltungNavigation-Tests
        // benutzen.
        Services.AddSingleton<AuthenticationStateProvider>(
            new RollenFake(admin ? Role.ADMINISTRATOR : Role.VERWALTUNG));
        var cut = MitDialogen<Optionen>();
        cut.WaitForState(() => cut.FindAll("[role=tab]").Count == 4);
        Register(cut, register);
        return cut;
    }

    private static void Register(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut, string text) =>
        cut.FindAll("[role=tab]").First(r => r.TextContent.Trim() == text).Click();

    [Test]
    public void Die_Seite_oeffnet_mit_den_Vereinsdaten()
    {
        Services.AddSingleton(ApiMit(new ApiHandler()));
        Services.AddSingleton<AuthenticationStateProvider>(new RollenFake(Role.ADMINISTRATOR));

        var cut = MitDialogen<Optionen>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("input[name='name']"), Has.Count.EqualTo(1)));
    }

    [Test]
    public void Die_Jahresfelder_zeigen_die_eingestellten_Jubilaeumsjahre()
    {
        var cut = Seite(new ApiHandler { Jahre = [1, 40] }, register: "Optionen");

        cut.WaitForAssertion(() => Assert.That(
            Enumerable.Range(0, 5).Select(i => cut.Find($"input[name='jahr-{i}']").GetAttribute("value") ?? ""),
            Is.EqualTo(new[] { "1", "40", "", "", "" })));
    }

    [Test]
    public void Gespeichert_werden_nur_die_ausgefuellten_Jahre()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler, register: "Optionen");

        cut.Find("input[name='jahr-3']").Change("40");
        cut.Find("input[name='jahr-0']").Change("");
        cut.Find("button.fs-optionen-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Patch));
        var patch = handler.Anfragen.Single(x => x.V == HttpMethod.Patch);
        Assert.That((patch.A, patch.R), Is.EqualTo(("/api/optionen", "{\"jubilaeumsjahre\":[10,25,40]}")));
    }

    [Test]
    public void Ein_doppeltes_Jahr_sperrt_das_Speichern_und_wird_benannt()
    {
        var cut = Seite(new ApiHandler(), register: "Optionen");

        cut.Find("input[name='jahr-4']").Change("5");

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("button.fs-optionen-speichern").HasAttribute("disabled"), Is.True);
            Assert.That(cut.Markup, Does.Contain("nur einmal vorkommen"));
        });
    }

    [Test]
    public void Eine_Verwaltungskraft_sieht_die_Jahre_aber_aendert_sie_nicht()
    {
        var cut = Seite(new ApiHandler(), admin: false, register: "Optionen");

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("input[name='jahr-0']").HasAttribute("disabled"), Is.True);
            Assert.That(cut.FindAll("button.fs-optionen-speichern"), Is.Empty);
        });
    }

    [Test]
    public void Die_Fusszeile_wird_bei_den_Texten_allein_gespeichert()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler, register: "Texte");

        cut.Find("textarea[name='druckfusszeile']").Change("Neue Zeile");
        cut.Find("button.fs-fusszeile-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Patch));
        var patch = handler.Anfragen.Single(x => x.V == HttpMethod.Patch);
        Assert.That((patch.A, patch.R), Is.EqualTo(("/api/vereinsdaten", "{\"druckfusszeile\":\"Neue Zeile\"}")));
    }

    [Test]
    public void Ungespeicherte_Vereinsdaten_ueberleben_das_Speichern_der_Fusszeile()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.Find("input[name='name']").Change("Noch nicht gespeichert");

        Register(cut, "Texte");
        cut.Find("textarea[name='druckfusszeile']").Change("Neue Zeile");
        cut.Find("button.fs-fusszeile-speichern").Click();
        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Patch));
        Register(cut, "Vereinsdaten");

        Assert.That(cut.Find("input[name='name']").GetAttribute("value"), Is.EqualTo("Noch nicht gespeichert"));
    }

    [TestCase(true, 1)]
    [TestCase(false, 0)]
    public void Dateien_hochladen_und_loeschen_kann_nur_der_Administrator(bool admin, int erwartet)
    {
        var cut = Seite(new ApiHandler(), admin, "Dateien");
        cut.WaitForState(() => cut.Markup.Contains("Satzung.pdf"));

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("input[type='file']"), Has.Count.EqualTo(erwartet));
            Assert.That(cut.FindAll("button").Count(b => b.TextContent.Trim() == "Löschen"), Is.EqualTo(erwartet));
            Assert.That(cut.FindAll("button").Count(b => b.TextContent.Trim() == "Herunterladen"), Is.EqualTo(1));
        });
    }

    [Test]
    public void Der_Briefkopf_ist_aus_dem_Serverstand_vorbelegt()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("input[name='name']").GetAttribute("value"), Is.EqualTo("Spielmannszug Musterstadt"));
            Assert.That(cut.Find("input[name='strasse']").GetAttribute("value"), Is.EqualTo("Hauptstrasse 3"));
            Assert.That(cut.Find("input[name='plz']").GetAttribute("value"), Is.EqualTo("12345"));
            Assert.That(cut.Find("input[name='ort']").GetAttribute("value"), Is.EqualTo("Musterstadt"));
            Assert.That(cut.Find("input[name='telefon']").GetAttribute("value"), Is.EqualTo("0123 111111"));
            Assert.That(cut.Find("input[name='email']").GetAttribute("value"), Is.EqualTo("vorstand@example.org"));
            Assert.That(cut.Find("input[name='webseite']").GetAttribute("value"), Is.EqualTo("https://example.org"));
            Assert.That(cut.Find("input[name='steuernummer']").GetAttribute("value"), Is.EqualTo("60/123/45678"));
            Assert.That(cut.Find("input[name='ustIdNr']").GetAttribute("value"), Is.EqualTo("DE123456789"));
            Assert.That(cut.Find("input[name='bankName']").GetAttribute("value"), Is.EqualTo("Sparkasse Musterstadt"));
            Assert.That(cut.Find("input[name='iban']").GetAttribute("value"), Is.EqualTo("DE02120300000000202051"));
            Assert.That(cut.Find("input[name='bic']").GetAttribute("value"), Is.EqualTo("BRLADE21BRS"));
            Assert.That(cut.Find("input[name='vertretenDurch']").GetAttribute("value"),
                Is.EqualTo("Hans Meier, 1. Vorsitzender"));
            Assert.That(cut.Find("input[name='umsatzsteuer']").GetAttribute("value"), Is.EqualTo("7"));
            // MudCheckBox schreibt `checked=""` nur bei true.
            Assert.That(cut.FindAll("input[type='checkbox']").First().HasAttribute("checked"), Is.True);
        });
    }

    [TestCase("name", "Spielmannszug Neu", "{\"name\":\"Spielmannszug Neu\"}")]
    [TestCase("strasse", "Marktplatz 1", "{\"strasse\":\"Marktplatz 1\"}")]
    [TestCase("plz", "28199", "{\"plz\":\"28199\"}")]
    [TestCase("ort", "Bremerhaven", "{\"ort\":\"Bremerhaven\"}")]
    [TestCase("telefon", "0123 999999", "{\"telefon\":\"0123 999999\"}")]
    [TestCase("email", "info@example.org", "{\"email\":\"info@example.org\"}")]
    [TestCase("webseite", "https://neu.example.org", "{\"webseite\":\"https://neu.example.org\"}")]
    [TestCase("steuernummer", "60/999/99999", "{\"steuernummer\":\"60/999/99999\"}")]
    [TestCase("ustIdNr", "DE999999999", "{\"ustIdNr\":\"DE999999999\"}")]
    [TestCase("bankName", "Volksbank", "{\"bankName\":\"Volksbank\"}")]
    [TestCase("iban", "DE02100500000054540402", "{\"iban\":\"DE02100500000054540402\"}")]
    [TestCase("bic", "BEVODEBB", "{\"bic\":\"BEVODEBB\"}")]
    [TestCase("vertretenDurch", "Eva Roth", "{\"vertretenDurch\":\"Eva Roth\"}")]
    public void Jedes_geaenderte_Feld_geht_einzeln_ins_PATCH(string feld, string wert, string erwartet)
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        cut.Find($"input[name='{feld}']").Change(wert);
        cut.Find("button.fs-briefkopf-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Patch));
        var patch = handler.Anfragen.First(x => x.V == HttpMethod.Patch);
        Assert.Multiple(() =>
        {
            Assert.That(patch.A, Is.EqualTo("/api/vereinsdaten"));
            // `Is.EqualTo` auf den GANZEN Rumpf (Regel 9): fuer DIESES Feld eine positive
            // Zusicherung, fuer die fuenfzehn anderen eine Abwesenheitszusicherung - und
            // zugleich der Nachweis, dass weder `id` noch `aktualisiertAm` mitgeht.
            Assert.That(patch.R, Is.EqualTo(erwartet));
        });
    }

    [Test]
    public void Ein_geleertes_Feld_wird_geloescht_nicht_uebergangen()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='bic']").Count == 1);

        cut.Find("input[name='bic']").Change("");
        cut.Find("button.fs-briefkopf-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Patch));
        // `FeldEingabe.Geaendert("", "BRLADE21BRS")` ergibt `Feld<string>.Mit(null)` -
        // ein geleertes Feld soll auch geloescht bleiben (Kommentar der Vorlage).
        Assert.That(handler.Anfragen.First(x => x.V == HttpMethod.Patch).R,
            Is.EqualTo("{\"bic\":null}"));
    }

    [Test]
    public void Der_Umsatzsteuersatz_geht_als_Zahl_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='umsatzsteuer']").Count == 1);

        // **Erst den Kleinunternehmer-Haken entfernen.** Die Fixture traegt ihn, und die
        // Maske sperrt das Zahlenfeld daraufhin. bUnit feuert die Bindung zwar auch an
        // einem `disabled`-Feld, der Test sicherte dann aber eine Eingabe zu, die kein
        // Benutzer machen kann - und die Sperrlogik bliebe in der gefaehrlichen Richtung
        // ungeprueft (Befund S1-8).
        cut.FindAll("input[type='checkbox']").First().Change(false);
        cut.WaitForState(() => !cut.Find("input[name='umsatzsteuer']").HasAttribute("disabled"));

        cut.Find("input[name='umsatzsteuer']").Change("19");
        cut.Find("button.fs-briefkopf-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Patch));
        // BEIDE Felder gehen hinaus - der Haken ist ja auch geaendert. Genau deshalb steht
        // hier `Is.EqualTo` auf den ganzen Rumpf und nicht `Does.Contain`.
        // Die Reihenfolge im JSON folgt der DEKLARATIONSreihenfolge von
        // `UpdateVereinsdatenDto` (dort steht `Kleinunternehmer` vor `UmsatzsteuerProzent`),
        // nicht der des Objektinitialisierers.
        Assert.That(handler.Anfragen.First(x => x.V == HttpMethod.Patch).R,
            Is.EqualTo("{\"kleinunternehmer\":false,\"umsatzsteuerProzent\":19}"));
    }

    [Test]
    public void Der_Kleinunternehmer_Haken_geht_als_Wahrheitswert_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[type='checkbox']").Count >= 1);

        cut.FindAll("input[type='checkbox']").First().Change(false);
        cut.Find("button.fs-briefkopf-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Patch));
        Assert.That(handler.Anfragen.First(x => x.V == HttpMethod.Patch).R,
            Is.EqualTo("{\"kleinunternehmer\":false}"));
    }

    [Test]
    public void Ohne_Aenderung_geht_ein_LEERES_PATCH_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        cut.Find("button.fs-briefkopf-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Patch));
        // Insbesondere KEIN `id` und KEIN `aktualisiertAm` - die Stelle, an der die
        // TypeScript-Fassung einen kritischen Fehler hatte. In C# ist er strukturell
        // unmoeglich (zwei verschiedene Typen), und hier steht der Nachweis.
        Assert.That(handler.Anfragen.First(x => x.V == HttpMethod.Patch).R, Is.EqualTo("{}"));
    }

    [Test]
    public void Die_LogoDateianhangId_geht_NIE_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        cut.Find("input[name='name']").Change("Neu");
        cut.Find("button.fs-briefkopf-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Patch));
        // Benannte Luecke: Die Vorlage hat keine Logo-Auswahl, und ein ungefragt
        // mitgeschickter Wert waere eine Aenderung, die niemand angefordert hat.
        // Abwesenheitszusicherung - durch Sabotage geprueft.
        Assert.That(handler.Anfragen.First(x => x.V == HttpMethod.Patch).R,
            Does.Not.Contain("logoDateianhangId"));
    }

    [Test]
    public void Nach_dem_Speichern_werden_die_Pflichtangaben_neu_geholt()
    {
        var handler = new ApiHandler { Fehlend = ["Bankverbindung"] };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);
        var vorher = handler.Anfragen.Count(x => x.A.EndsWith("/pflichtangaben"));

        cut.Find("input[name='iban']").Change("DE02100500000054540402");
        cut.Find("button.fs-briefkopf-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Count(x => x.A.EndsWith("/pflichtangaben")) == vorher + 1);
        Assert.Pass();
    }

    /// Das Nachschlagen der Pflichtangaben ist ein ZWEITER Vorgang. Faellt es aus, ist das
    /// Speichern trotzdem gelungen - die Seite darf weder das Gegenteil melden noch das
    /// ausgefuellte Formular gegen eine Fehlerseite tauschen.
    [Test]
    public void Ein_Ausfall_beim_Nachladen_loescht_das_Formular_nicht()
    {
        var handler = new ApiHandler { Fehlend = ["Bankverbindung"] };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        // Erst JETZT faellt die Pflichtangaben-Abfrage aus - das erste Laden ist durch.
        handler.Fallen.Add("/pflichtangaben");
        cut.Find("input[name='name']").Change("Spielmannszug Neu");
        cut.Find("button.fs-briefkopf-speichern").Click();

        cut.WaitForState(() => cut.FindAll(".fs-nachladefehler").Count == 1);
        var snackbar = Services.GetRequiredService<ISnackbar>();
        Assert.Multiple(() =>
        {
            // Das Formular steht noch da, samt Wert. Angezeigt wird der Stand, mit dem
            // der Server geantwortet hat (die Attrappe gibt die Fixture zurueck) - und
            // nicht die Fehlerseite, die `Ladezustand` an seiner Stelle rendern wuerde.
            Assert.That(cut.FindAll("input[name='name']"), Has.Count.EqualTo(1));
            Assert.That(cut.Find("input[name='name']").GetAttribute("value"), Is.EqualTo("Spielmannszug Musterstadt"));
            // Und die alte Marke bleibt stehen, statt auf "vollständig" umzuspringen.
            Assert.That(cut.Find(".fs-pflichtangaben").TextContent, Does.Contain("Bankverbindung"));
            Assert.That(cut.Find(".fs-nachladefehler").TextContent, Does.Contain("Angezeigt wird der zuletzt bekannte Stand."));
            // Gemeldet wird der Erfolg des Speicherns, nicht sein Gegenteil.
            Assert.That(snackbar.ShownSnackbars.Select(s => s.Message),
                Has.Some.Contains("Vereinsdaten gespeichert."));
            Assert.That(snackbar.ShownSnackbars.Select(s => s.Message),
                Has.None.Contains("konnten nicht gespeichert werden"));
        });
    }

    /// Zwischenzustand, also ein ANHALTBARES Speichern (Regel 2 der Testbasis): Mit einem
    /// sofort antwortenden Handler waere die Zusicherung in beide Richtungen gruen.
    [Test]
    public void Waehrend_des_Speicherns_ist_der_Knopf_gesperrt_und_sagt_es()
    {
        var halt = new TaskCompletionSource();
        var handler = new ApiHandler { PatchHaelt = halt };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        cut.Find("input[name='name']").Change("Neu");
        cut.Find("button.fs-briefkopf-speichern").Click();

        cut.WaitForState(() => cut.Find("button.fs-briefkopf-speichern").HasAttribute("disabled"));
        Assert.That(cut.Find("button.fs-briefkopf-speichern").TextContent, Does.Contain("Wird gespeichert"));

        halt.SetResult();
        cut.WaitForState(() => !cut.Find("button.fs-briefkopf-speichern").HasAttribute("disabled"));
        Assert.That(cut.Find("button.fs-briefkopf-speichern").TextContent, Does.Contain("Speichern"));
    }

    [Test]
    public void Fehlende_Pflichtangaben_stehen_ganz_oben()
    {
        var handler = new ApiHandler
        {
            Fehlend = ["Anschrift des Vereins", "Bankverbindung"],
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll(".fs-pflichtangaben").Count == 1);

        var marke = cut.Find(".fs-pflichtangaben");
        Assert.Multiple(() =>
        {
            // Die ZAHL auf einen Blick (Befund S3-5) - Einzahl und Mehrzahl unterschieden.
            Assert.That(cut.Find(".fs-pflichtangaben-zahl").TextContent.Trim(),
                Is.EqualTo("2 Pflichtangaben fehlen."));
            Assert.That(marke.TextContent, Does.Contain("Rechnungen sind ohne diese Angaben nicht ordnungsgemäß"));
            Assert.That(marke.TextContent, Does.Contain("Anschrift des Vereins"));
            Assert.That(marke.TextContent, Does.Contain("Bankverbindung"));
            Assert.That(marke.TextContent, Does.Contain("Steuerberater"));
            Assert.That(marke.GetAttribute("role"), Is.EqualTo("alert"));
        });
    }

    [Test]
    public void Eine_einzelne_fehlende_Angabe_steht_in_der_Einzahl()
    {
        var cut = Seite(new ApiHandler { Fehlend = ["Bankverbindung"] });
        cut.WaitForState(() => cut.FindAll(".fs-pflichtangaben").Count == 1);

        Assert.That(cut.Find(".fs-pflichtangaben-zahl").TextContent.Trim(),
            Is.EqualTo("1 Pflichtangabe fehlt."));
    }

    [Test]
    public void Vollstaendige_Angaben_bekommen_die_gruene_Marke()
    {
        var cut = Seite(new ApiHandler { Fehlend = [] });
        cut.WaitForState(() => cut.FindAll(".fs-pflichtangaben").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".fs-pflichtangaben").TextContent,
                Does.Contain("Rechnungsangaben vollständig"));
            Assert.That(cut.Find(".fs-pflichtangaben").GetAttribute("role"), Is.EqualTo("status"));
        });
    }

    [Test]
    public void Eine_Verwaltungskraft_darf_lesen_aber_nicht_speichern()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler, admin: false);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        Assert.Multiple(() =>
        {
            // Lesen geht: Der Wert steht da.
            Assert.That(cut.Find("input[name='name']").GetAttribute("value"), Is.EqualTo("Spielmannszug Musterstadt"));
            // Speichern nicht: kein Knopf, alle Felder gesperrt, und ein Satz dazu.
            // Abwesenheitszusicherung - durch Sabotage geprueft.
            Assert.That(cut.FindAll("button.fs-briefkopf-speichern"), Is.Empty);
            Assert.That(cut.Find("input[name='name']").HasAttribute("disabled"), Is.True);
            Assert.That(cut.Find(".fs-nur-lesen").TextContent,
                Does.Contain("Diese Angaben ändert der Administrator."));
        });
    }

    /// Der Knopf ist weg - das Formular selbst ist es nicht. Ein abgesendetes Formular
    /// (Eingabetaste im Textfeld, ein zurechtgebogenes DOM) darf trotzdem kein PATCH
    /// ausloesen: Verriegelt, nicht nur versteckt. Der Server haelt die Regel ohnehin.
    [Test]
    public void Eine_Verwaltungskraft_loest_auch_ueber_das_Formular_kein_PATCH_aus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler, admin: false);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        cut.Find("form").Submit();

        Assert.That(handler.Anfragen.Where(x => x.V == HttpMethod.Patch), Is.Empty);
    }

    [Test]
    public void Ein_Administrator_sieht_den_Nur_Lesen_Satz_nicht()
    {
        var cut = Seite(new ApiHandler(), admin: true);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll(".fs-nur-lesen"), Is.Empty);
            Assert.That(cut.Find("input[name='name']").HasAttribute("disabled"), Is.False);
        });
    }

    [Test]
    public void Der_Umsatzsteuersatz_ist_bei_Kleinunternehmern_gesperrt()
    {
        // Die Fixture traegt Kleinunternehmer = true.
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("input[name='umsatzsteuer']").Count == 1);

        Assert.That(cut.Find("input[name='umsatzsteuer']").HasAttribute("disabled"), Is.True);

        cut.FindAll("input[type='checkbox']").First().Change(false);
        cut.WaitForState(() => !cut.Find("input[name='umsatzsteuer']").HasAttribute("disabled"));
        Assert.Pass();
    }

    [Test]
    public void Die_Druckvorlagen_sind_vorbelegt_auch_die_noch_nie_gespeicherte()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        // Der zweite Reiter laedt seine Felder erst beim Anklicken - nur das aktive Blatt
        // der Reiterleiste rendert.
        cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Texte")).Click();
        cut.WaitForState(() => cut.FindAll("textarea[name='einleitung-RECHNUNG']").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("textarea[name='einleitung-RECHNUNG']").TextContent,
                Is.EqualTo("Fuer unseren Auftritt berechnen wir:"));
            Assert.That(cut.Find("textarea[name='schluss-RECHNUNG']").TextContent,
                Is.EqualTo("Zahlbar in 14 Tagen."));
            // Die SPIELAUFTRAG-Vorlage hat Id 0 und leere Texte - die Felder sind da,
            // nur leer. Die Id ist KEIN Existenznachweis.
            Assert.That(cut.FindAll("textarea[name='einleitung-SPIELAUFTRAG']"), Has.Count.EqualTo(1));
            Assert.That(cut.Find("textarea[name='einleitung-SPIELAUFTRAG']").TextContent, Is.Empty);
        });
    }

    /// JE DOKUMENTART ein Fall (Befund B-2 der Modulpruefung): Der Reiter zeigt zwei Karten
    /// mit je einem gleich beschrifteten Speichern-Knopf. Der Test griff bis zur
    /// Korrekturrunde ueber `FindAll("button").First(...)` - also immer den ERSTEN - und der
    /// zweite Knopf war auf nichts festgenagelt: Beide auf `vorlagen[0].Dokumentart`
    /// umzuverdrahten liess 38 von 38 Tests gruen. Deshalb greift der Test jetzt ueber
    /// `button.fs-vorlage-speichern-{Dokumentart}`, und beide Karten haben einen Fall.
    [TestCase(Dokumentart.SPIELAUFTRAG, "Hiermit bestaetigen wir:")]
    [TestCase(Dokumentart.RECHNUNG, "Wir berechnen Ihnen:")]
    public void Die_Vorlage_wird_ueber_die_Dokumentart_gespeichert_nicht_ueber_die_Id(
        Dokumentart art, string einleitung)
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);
        cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Texte")).Click();
        cut.WaitForState(() => cut.FindAll($"textarea[name='einleitung-{art}']").Count == 1);

        cut.Find($"textarea[name='einleitung-{art}']").Change(einleitung);
        cut.Find($"button.fs-vorlage-speichern-{art}").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Patch));
        var patch = handler.Anfragen.Single(x => x.V == HttpMethod.Patch);
        Assert.Multiple(() =>
        {
            // Pfadzusicherung (Regel 9): der Enum-NAME, nicht die Id (0 bzw. 31).
            Assert.That(patch.A, Is.EqualTo($"/api/vereinsdaten/druckvorlagen/{art}"));
            Assert.That(patch.R, Is.EqualTo($"{{\"einleitung\":\"{einleitung}\"}}"));
        });
    }

    [Test]
    public void Eine_Verwaltungskraft_bekommt_auch_bei_den_Vorlagen_keinen_Speichern_Knopf()
    {
        var cut = Seite(new ApiHandler(), admin: false);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);
        cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Texte")).Click();
        cut.WaitForState(() => cut.FindAll("textarea[name='einleitung-RECHNUNG']").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("button").Any(b => b.TextContent.Contains("Speichern")), Is.False);
            Assert.That(cut.Find("textarea[name='einleitung-RECHNUNG']").HasAttribute("disabled"), Is.True);
        });
    }

    [Test]
    public void Ein_abgelehntes_Speichern_zeigt_die_Servermeldung()
    {
        var handler = new ApiHandler
        {
            PatchFehler = (HttpStatusCode.Forbidden, "Nur Administratoren dürfen die Vereinsdaten ändern."),
        };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        cut.Find("input[name='name']").Change("Neu");
        cut.Find("button.fs-briefkopf-speichern").Click();

        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        Assert.That(snackbar.ShownSnackbars.Last().Message,
            Does.Contain("Nur Administratoren dürfen die Vereinsdaten ändern."));
    }

    /// Der Regelfall der serverseitigen Ablehnung: Die Rollenwache antwortet mit dem
    /// englischen Rahmenwerkstext "Forbidden resource". Der darf nicht auf einem deutschen
    /// Formular landen - und verschluckt werden darf die Ablehnung erst recht nicht.
    [Test]
    public void Eine_403_ohne_eigene_Meldung_wird_auf_Deutsch_erklaert()
    {
        var handler = new ApiHandler { PatchFehler = (HttpStatusCode.Forbidden, "Forbidden resource") };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        cut.Find("input[name='name']").Change("Neu");
        cut.Find("button.fs-briefkopf-speichern").Click();

        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        Assert.Multiple(() =>
        {
            Assert.That(snackbar.ShownSnackbars.Last().Message, Is.EqualTo("Dafür fehlt dir die Berechtigung."));
            Assert.That(snackbar.ShownSnackbars.Last().Severity, Is.EqualTo(Severity.Error));
            // Das Formular bleibt stehen, mit der Eingabe des Benutzers.
            Assert.That(cut.Find("input[name='name']").GetAttribute("value"), Is.EqualTo("Neu"));
        });
    }

    [Test]
    public void Ein_abgelehntes_Vorlagenspeichern_zeigt_die_Servermeldung()
    {
        var handler = new ApiHandler { PatchFehler = (HttpStatusCode.Forbidden, "Forbidden resource") };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);
        cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Texte")).Click();
        cut.WaitForState(() => cut.FindAll("textarea[name='einleitung-SPIELAUFTRAG']").Count == 1);

        cut.Find("textarea[name='einleitung-SPIELAUFTRAG']").Change("Hiermit bestaetigen wir:");
        cut.Find("button.fs-vorlage-speichern-SPIELAUFTRAG").Click();

        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        Assert.That(snackbar.ShownSnackbars.Last().Message, Is.EqualTo("Dafür fehlt dir die Berechtigung."));
    }

    [Test]
    public void Faellt_eine_der_drei_Abfragen_aus_meldet_die_Seite_es()
    {
        var handler = new ApiHandler();
        handler.Fallen.Add("/pflichtangaben");

        Services.AddSingleton(ApiMit(handler));
        Services.AddSingleton<AuthenticationStateProvider>(new RollenFake(Role.ADMINISTRATOR));
        var cut = MitDialogen<Optionen>();

        // KEIN `Notfalls` (Regel 1): Eine ausgefallene Pflichtangaben-Abfrage liesse
        // sonst die GRUENE Marke stehen - "Rechnungsangaben vollständig", obwohl niemand
        // nachgesehen hat. Das ist die gefaehrlichste der drei Stellen, weil sie beruhigt.
        cut.WaitForState(() => cut.FindAll("div[role='alert']").Count >= 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden."));
            Assert.That(cut.FindAll(".fs-pflichtangaben"), Is.Empty);
        });
    }

    [Test]
    public void Ohne_Vereinsnamen_ist_der_Speichern_Knopf_gesperrt()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        cut.Find("input[name='name']").Change("");

        cut.WaitForState(() => cut.Find("button.fs-briefkopf-speichern").HasAttribute("disabled"));
        Assert.Pass();
    }

    [Test]
    public void Die_Seite_bietet_keine_Logo_Auswahl_an()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        // Benannte Luecke: Die Vorlage hat dafuer keine Bedienflaeche.
        // Abwesenheitszusicherung - durch Sabotage geprueft.
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("input[type='file']"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("Logo"));
        });
    }
    /// Befund B-7 der Modulpruefung: `PflichtangabenNachladen` baute das Fangmuster von Hand
    /// nach - inhaltlich richtig, aber die vierte Kopie derselben fuenf Zeilen. Der Sonderweg
    /// war die abweichende MELDUNG, also ist sie jetzt ein Parameter von
    /// `Ladehelfer.Fehlermeldung`. Dieser Test haelt genau das fest: Faellt die Nachfrage aus,
    /// steht die eigene Meldung da - nicht die allgemeine "Die Daten konnten nicht geladen
    /// werden." - und das gelungene Speichern bleibt ein gelungenes Speichern.
    [Test]
    public void Eine_ausgefallene_Nachfrage_der_Pflichtangaben_meldet_sich_mit_eigenem_Satz()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("input[name='name']").Count == 1);

        // Erst NACH dem ersten Laden: Die Seite steht, nur die Nachfrage geht daneben.
        handler.Fallen.Add("/pflichtangaben");
        cut.Find("input[name='name']").Change("Neu");
        cut.Find("button.fs-briefkopf-speichern").Click();

        cut.WaitForState(() => cut.FindAll(".fs-nachladefehler").Count == 1);
        var snackbar = Services.GetRequiredService<ISnackbar>();
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".fs-nachladefehler").TextContent,
                Does.Contain("Die Pflichtangaben konnten nicht neu geprüft werden."));
            Assert.That(cut.Find(".fs-nachladefehler").TextContent,
                Does.Not.Contain("Die Daten konnten nicht geladen werden."));
            Assert.That(snackbar.ShownSnackbars.Last().Message, Is.EqualTo("Vereinsdaten gespeichert."));
        });
    }

    // -- Die eigene Fusszeile (Nutzer am 2026-09-20) ---------------------------------
    //
    // Sie steht NICHT in der TestCase-Liste oben: Das Feld ist mehrzeilig und rendert
    // deshalb ein <textarea>, kein <input> - der Selektor jener Liste traefe es nicht.

    [Test]
    public void Die_Fusszeile_ist_aus_dem_Serverstand_vorbelegt()
    {
        var cut = Seite(new ApiHandler(), register: "Texte");

        Assert.That(cut.Find("textarea[name='druckfusszeile']").GetAttribute("value"),
                    Is.EqualTo("Wir spielen seit 1925."));
    }

    [Test]
    public void Die_geaenderte_Fusszeile_geht_ins_PATCH()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler, register: "Texte");

        cut.Find("textarea[name='druckfusszeile']").Change("Erste Zeile\nZweite Zeile");
        cut.Find("button.fs-fusszeile-speichern").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Patch));
        var patch = handler.Anfragen.First(x => x.V == HttpMethod.Patch);
        // Der ganze Rumpf (Regel 9): Der Zeilenumbruch geht als \n mit, und sonst nichts.
        Assert.That(patch.R, Is.EqualTo("{\"druckfusszeile\":\"Erste Zeile\\nZweite Zeile\"}"));
    }
}
