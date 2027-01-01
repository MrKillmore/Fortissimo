using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Nachrichten;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

/// Die Liste der versendeten Nachrichten. Eine Nachricht ist unveraenderlich - es gibt
/// weder PATCH noch DELETE fuer eine einzelne; die einzige zerstoererische Handlung ist
/// das pauschale Bereinigen.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class NachrichtenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];
        public List<NachrichtDto> Nachrichten { get; set; } = [];
        public int Geloescht { get; set; } = 7;
        public (HttpStatusCode Stand, string Meldung)? BereinigenFehler { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            var rumpf = a.Content is null ? "" : await a.Content.ReadAsStringAsync(ct);
            Anfragen.Add((a.Method, a.RequestUri!.PathAndQuery, rumpf));
            if (a.RequestUri!.AbsolutePath.EndsWith("/bereinigen"))
            {
                if (BereinigenFehler is { } f)
                    return new HttpResponseMessage(f.Stand)
                    {
                        Content = JsonContent.Create(
                            new { statusCode = (int)f.Stand, message = f.Meldung, error = "Conflict" },
                            options: JsonVertrag.Optionen),
                    };
                return Antwort(new { geloescht = Geloescht });
            }
            return Antwort(Nachrichten);
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    private static NachrichtZustellungDto Z(int id, int nachrichtId, ZustellStatus status) =>
        new(id, nachrichtId, 40 + id, NachrichtKanal.EMAIL, $"m{id}@example.org", status, null,
            new DateTime(2026, 4, 1, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 4, 1, 9, 59, 0, DateTimeKind.Utc));

    /// Fixture-Regel: Id 77 (nicht 1), zwei Kanaele (nicht der Standardfall PUSH allein),
    /// zwei Empfaenger, drei Zustellungen mit DREI verschiedenen Staenden, CreatedAt mit
    /// einer Uhrzeit, die beim Umrechnen nach Berlin den TAG wechselt.
    private static NachrichtDto Nachricht(int id = 77, string betreff = "Probe faellt aus",
        NachrichtKanal[]? kanaele = null, List<NachrichtZustellungDto>? zustellungen = null,
        string text = "Die Probe am Donnerstag entfaellt.") => new(
        id, betreff, text,
        kanaele ?? [NachrichtKanal.PUSH, NachrichtKanal.EMAIL], 21,
        // 23:30 UTC am 31.03. ist in Berlin bereits der 01.04. (Sommerzeit, +2).
        new DateTime(2026, 3, 31, 23, 30, 0, DateTimeKind.Utc),
        new DateTime(2026, 3, 31, 23, 30, 5, DateTimeKind.Utc),
        new DateTime(2026, 3, 31, 23, 31, 0, DateTimeKind.Utc),
        null, null, null,
        [new(101, id, 41), new(102, id, 42)],
        zustellungen ?? [Z(1, id, ZustellStatus.GESENDET), Z(2, id, ZustellStatus.FEHLGESCHLAGEN),
                         Z(3, id, ZustellStatus.KEINE_ADRESSE)]);

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(ApiHandler handler)
    {
        Services.AddSingleton(ApiMit(handler));
        return MitDialogen<Nachrichten>();
    }

    [Test]
    public void Die_fuenf_sichtbaren_Spalten_zeigen_Betreff_Kanaele_Empfaenger_Zustellung_und_Datum()
    {
        var handler = new ApiHandler { Nachrichten = [Nachricht()] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        var zellen = cut.FindAll("tbody tr td").Select(z => z.TextContent.Trim()).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(zellen[0], Is.EqualTo("Probe faellt aus"));
            Assert.That(zellen[1], Is.EqualTo("Push, E-Mail"));
            Assert.That(zellen[2], Is.EqualTo("2"));
            Assert.That(zellen[3], Is.EqualTo("1/3 · 1 fehlgeschlagen · 1 ohne Adresse"));
            // 31.03. 23:30 UTC ist in Berlin der 01.04. - ein Tagesdatum ohne Umrechnung
            // staende hier auf dem falschen Tag.
            Assert.That(zellen[4], Does.StartWith("01.04.2026"));
        });
    }

    [Test]
    public void Eine_Nachricht_ohne_Zustellungen_heisst_nur_Postfach()
    {
        var handler = new ApiHandler
        {
            Nachrichten = [Nachricht(kanaele: [NachrichtKanal.PUSH], zustellungen: [])],
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        var zellen = cut.FindAll("tbody tr td").Select(z => z.TextContent.Trim()).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(zellen[1], Is.EqualTo("Push"));
            Assert.That(zellen[3], Is.EqualTo("nur Postfach"));
        });
    }

    [Test]
    public void Die_Suche_trifft_auch_den_verborgenen_Text()
    {
        var handler = new ApiHandler
        {
            Nachrichten =
            [
                Nachricht(77, "Probe faellt aus"),
                // **Anderer Text als die erste Fixture** - sonst waeren Anfangs- und
                // Endzustand beide "zwei Zeilen", der Test waere schon vor dem `Input`
                // wahr und meldete sich bei einem Fehler als Zeitueberschreitung statt als
                // Zusicherung.
                Nachricht(78, "Auftritt bestaetigt", text: "Der Auftritt findet statt."),
            ],
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        // "Donnerstag" steht NUR im Text der ersten Nachricht, und die Spalte "Text" ist
        // StandardVerborgen. `ImmerSuchen` ist die ausdrueckliche Ausnahme von "eine
        // ausgeblendete Spalte darf nicht filtern".
        cut.Find("input[type='search']").Input("Donnerstag");

        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        Assert.That(cut.Find("tbody tr").TextContent, Does.Contain("Probe faellt aus"));
    }

    [Test]
    public void Der_Zeilenklick_fuehrt_auf_die_Detailseite()
    {
        var handler = new ApiHandler { Nachrichten = [Nachricht(77)] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.Find("tbody tr").Click();

        // Pfadzusicherung (Regel 9): 77, nicht 1.
        Assert.That(Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("/nachrichten/77"));
    }

    /// Wirkung statt Anwesenheit: Der Knopf war nur darauf geprueft, DASS es ihn gibt
    /// (Befund K-4 der Modulpruefung, dasselbe Muster wie im Modul Dateien). Eine
    /// Umverdrahtung auf ein falsches Ziel waere gruen geblieben.
    [Test]
    public void Neue_Nachricht_fuehrt_auf_die_Verfassen_Maske()
    {
        var handler = new ApiHandler { Nachrichten = [Nachricht(77)] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        var knopf = cut.FindAll("a.mud-button-root").Single(a => a.TextContent.Trim() == "Neue Nachricht");
        Assert.That(knopf.GetAttribute("href"), Is.EqualTo("/nachrichten/neu"));
    }

    [Test]
    public void Bereinigen_fragt_erst_und_nennt_dann_die_Zahl()
    {
        var handler = new ApiHandler { Nachrichten = [Nachricht()], Geloescht = 7 };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        cut.FindAll("button").First(b => b.TextContent.Contains("Jetzt bereinigen")).Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("div.mud-dialog").TextContent, Does.Contain("älter als drei Monate"));
            // Der Knopf heisst "Bereinigen", nicht "Löschen" - die Aufschrift darf der
            // Frage darueber nicht widersprechen.
            Assert.That(cut.FindAll("div.mud-dialog button").Any(b => b.TextContent.Trim()
                .Equals("Bereinigen", StringComparison.OrdinalIgnoreCase)), Is.True);
        });

        cut.FindAll("div.mud-dialog button").First(b => b.TextContent.Contains("Bereinigen")).Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.A == "/api/nachrichten/bereinigen"));
        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        Assert.That(snackbar.ShownSnackbars.Last().Message?.ToString(), Does.Contain("7 Nachrichten entfernt."));
    }

    [TestCase(0, "Nichts zu bereinigen: keine Nachricht ist älter als drei Monate.")]
    [TestCase(1, "1 Nachricht entfernt.")]
    [TestCase(12, "12 Nachrichten entfernt.")]
    public void Die_Meldung_unterscheidet_Null_Einzahl_und_Mehrzahl(int geloescht, string erwartet)
    {
        var handler = new ApiHandler { Nachrichten = [Nachricht()], Geloescht = geloescht };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        cut.FindAll("button").First(b => b.TextContent.Contains("Jetzt bereinigen")).Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);
        cut.FindAll("div.mud-dialog button").First(b => b.TextContent.Contains("Bereinigen")).Click();

        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        // GENAU eine Snackbar: `RueckfrageDialog.ErfolgsMeldung` ist leer, und
        // `Rueckmeldung.Erfolg("")` zeigt nachweislich nichts.
        Assert.Multiple(() =>
        {
            Assert.That(snackbar.ShownSnackbars.Count(), Is.EqualTo(1));
            Assert.That(snackbar.ShownSnackbars.Single().Message?.ToString(), Is.EqualTo(erwartet));
        });
    }

    [Test]
    public void Nach_dem_Bereinigen_wird_die_Liste_neu_geholt()
    {
        var handler = new ApiHandler { Nachrichten = [Nachricht()] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        var vorher = handler.Anfragen.Count(x => x.A == "/api/nachrichten");

        cut.FindAll("button").First(b => b.TextContent.Contains("Jetzt bereinigen")).Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);
        cut.FindAll("div.mud-dialog button").First(b => b.TextContent.Contains("Bereinigen")).Click();

        cut.WaitForState(() => handler.Anfragen.Count(x => x.A == "/api/nachrichten") == vorher + 1);
        Assert.Pass();
    }

    [Test]
    public void Scheitert_das_Bereinigen_bleibt_der_Dialog_offen_und_zeigt_die_Servermeldung()
    {
        var handler = new ApiHandler
        {
            Nachrichten = [Nachricht()],
            BereinigenFehler = (HttpStatusCode.Conflict, "Eine Bereinigung läuft bereits."),
        };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
        cut.FindAll("button").First(b => b.TextContent.Contains("Jetzt bereinigen")).Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 1);
        cut.FindAll("div.mud-dialog button").First(b => b.TextContent.Contains("Bereinigen")).Click();

        cut.WaitForState(() => cut.Find("div.mud-dialog").TextContent.Contains("Eine Bereinigung läuft bereits."));
        Assert.That(cut.FindAll("div.mud-dialog"), Has.Count.EqualTo(1));
    }

    [Test]
    public void Die_Seite_bietet_weder_Bearbeiten_noch_Einzelloeschen_an()
    {
        var handler = new ApiHandler { Nachrichten = [Nachricht()] };

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        // Abwesenheitszusicherung (Regel 7): Es gibt weder PATCH noch DELETE fuer eine
        // einzelne Nachricht. Nachgewiesen ueber die Sabotage "eine Zeilenaktion ergaenzen".
        Assert.That(cut.FindAll("tbody tr button"), Is.Empty);
    }

    [Test]
    public void Der_Anhanginhalt_steht_in_KEINER_Spalte()
    {
        // Die eine begruendete Ausnahme von der Vollstaendigkeitsregel - das Feld traegt
        // die ganze Datei als Base64. Abwesenheitszusicherung, nachgewiesen ueber die
        // Sabotage "eine Spalte Anhanginhalt ergaenzen".
        var mitAnhang = Nachricht() with
        {
            AnhangDateiname = "satzung.pdf",
            AnhangMimeType = "application/pdf",
            AnhangInhalt = "JVBERi0xLjQKBASE64",
        };
        var cut = Seite(new ApiHandler { Nachrichten = [mitAnhang] });
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);

        // Geprueft wird die SPALTENLISTE, nicht das Markup: Die Spaltenauswahl rendert ihre
        // Eintraege erst beim Aufklappen, eine verborgene Spalte "Anhanginhalt" stuende
        // also nirgends im Markup - die Sabotage blieb mit einer blossen Markup-Pruefung
        // gruen (am 2026-09-12 gemessen). Hier trifft sie.
        var spalten = cut.FindComponent<Tabelle<NachrichtDto>>().Instance.Spalten;
        Assert.Multiple(() =>
        {
            Assert.That(spalten.Any(s => s.Titel.Contains("inhalt", StringComparison.OrdinalIgnoreCase)),
                Is.False, "Keine Spalte traegt den Anhangsinhalt.");
            Assert.That(spalten.Any(s => s.Text(mitAnhang).Contains("JVBERi0xLjQKBASE64")),
                Is.False, "Keine Spalte gibt den Base64-Inhalt aus.");
            Assert.That(cut.Markup, Does.Not.Contain("JVBERi0xLjQKBASE64"));
            // Dateiname und MIME-Typ stehen dagegen sehr wohl zur Wahl - sie beantworten
            // "haengt etwas dran?" vollstaendig.
            Assert.That(spalten.Select(s => s.Titel), Does.Contain("Anhang").And.Contains("Anhang-Typ"));
        });
    }
}
