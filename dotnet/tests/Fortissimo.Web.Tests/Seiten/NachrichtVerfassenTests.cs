using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Nachrichten;
using Fortissimo.Shared.Probenreihen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Shared.Termine;
using Fortissimo.Shared.Zusagen;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Die Maske zum Verfassen. Heisst nicht `NachrichtNeuTests` - der Name gehoert seit
/// Plan 3 zur Mitglieder-Seite `Seiten/Mein/NachrichtNeu.razor`.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class NachrichtVerfassenTests : SeitenTestBasis
{
    /// Die Fixtures dieser Datei. Keine Id ist 1, und keine traegt den Wert, den ein
    /// leeres Formular ohnehin haette: Register 62 ist der ZWEITE Registerwert,
    /// Probenreihe 71 die aktive von zweien, der Termin hat die Id 84.
    private static class Testdaten
    {
        /// 41 hat ein Konto und Register 61, 42 hat KEIN Konto und Register 62,
        /// 43 hat ein Konto und Probenreihe 71, 44 ist ausgetreten.
        public static List<MitgliedDto> Mitglieder =>
        [
            M(41, register: 61, userId: 301),
            M(42, register: 62, userId: null),
            M(43, probenreihe: 71, userId: 302),
            M(44, userId: 303, austritt: new DateTime(2020, 3, 1, 0, 0, 0, DateTimeKind.Utc)),
        ];

        /// Der Termin des Schnellfilters "Zugesagt für Termin".
        public static TerminMitVorgaengenDto Termin =>
            new(84, null, "Osterumzug", new DateTime(2026, 4, 5, 0, 0, 0, DateTimeKind.Utc), 9, 12, 45000,
                TerminStatus.BESTAETIGT, true, "Marktplatz", "14:00", "Probenraum", "13:00", 180, 60,
                "Antreten, Standkonzert", null, null, new DateTime(2026, 1, 8, 9, 0, 0, DateTimeKind.Utc),
                [], null, null);

        /// Die Antwort des POST - Id 88, damit der Sprung auf die Detailseite zusicherbar
        /// ist. Zustellungen leer: Der Server beginnt den Versand erst, nachdem er
        /// geantwortet hat.
        public static NachrichtDto Angelegt =>
            new(88, "Probe faellt aus", "Die Probe entfaellt.", [NachrichtKanal.PUSH], 21,
                new DateTime(2026, 3, 31, 23, 30, 0, DateTimeKind.Utc), null, null, null, null, null,
                [new(101, 88, 41)], []);

        private static MitgliedDto M(int id, int? register = null, int? probenreihe = null,
            int? userId = null, DateTime? austritt = null) =>
            new(id, $"M-{id:000}", 2, "Vorname", $"Nach{id}", 3,
                new DateTime(1994, 7, 2, 0, 0, 0, DateTimeKind.Utc), null, null, null, null,
                $"m{id}@example.org", 6, new DateTime(2015, 3, 1, 0, 0, 0, DateTimeKind.Utc), austritt,
                register, userId,
                new DateTime(2015, 3, 1, 0, 0, 0, DateTimeKind.Utc), true, true, null, null, null, false,
                [], probenreihe is { } p ? [new ProbenreiheZeileDto(id, p)] : []);
    }

    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];
        public HashSet<string> Fallen { get; } = [];

        /// Gesetzt: Der POST haengt, bis der Test ihn freigibt - nur so laesst sich
        /// "Wird gesendet…" ueberhaupt beobachten (Regel der Testbasis: ein sofort
        /// antwortender Handler macht jeden Zwischenzustand unbeobachtbar).
        public TaskCompletionSource? Bremse { get; set; }

        /// Dasselbe fuer die Zusagen des Terminfilters: Nur mit haengender Antwort laesst
        /// sich beobachten, was das Auswahlfeld WAEHREND des Ladens tut.
        public TaskCompletionSource? ZusagenBremse { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            var pfad = a.RequestUri!.PathAndQuery;
            var rumpf = a.Content is null ? "" : await a.Content.ReadAsStringAsync(ct);
            Anfragen.Add((a.Method, pfad, rumpf));
            if (Fallen.Any(f => pfad.Contains(f))) throw new HttpRequestException("Verbindung fehlgeschlagen");

            if (a.Method == HttpMethod.Post && pfad == "/api/nachrichten")
            {
                if (Bremse is { } b) await b.Task;
                return Antwort(Testdaten.Angelegt);
            }
            // Der Schluessel wird AUSGEWERTET: Ein Handler, der jede Stammdaten-Abfrage
            // gleich beantwortet, hebelt die Zusicherung aus, die er tragen soll.
            if (pfad == "/api/stammdaten/register-stimmlagen")
                return Antwort(new List<StammdatenWertDto>
                    { new(61, 5, "Flöte", 10, true), new(62, 5, "Trommel", 20, true) });
            if (pfad.StartsWith("/api/stammdaten/")) return Antwort(new List<StammdatenWertDto>());
            if (pfad.StartsWith("/api/probenreihen"))
                return Antwort(new List<ProbenreiheDto>
                {
                    new(71, "Anfänger", 2, "18:00", "19:00", "Saal", 10, true),
                    new(72, "Alte Reihe", 3, "18:00", "19:00", "Saal", 20, false),
                });
            // Vor "/api/termine": der laengere Pfad zuerst.
            if (pfad.StartsWith("/api/termine/") && pfad.EndsWith("/zusagen"))
            {
                if (ZusagenBremse is { } zb) await zb.Task;
                return Antwort(new List<ZusageDto>
                {
                    new(201, 84, 42, "u-1", ZusageStatus.ZUGESAGT),
                    new(202, 84, 43, "u-2", ZusageStatus.ABGESAGT),
                });
            }
            if (pfad.StartsWith("/api/termine"))
                return Antwort(new List<TerminMitVorgaengenDto> { Testdaten.Termin });
            if (pfad.StartsWith("/api/mitglieder")) return Antwort(Testdaten.Mitglieder);
            return Antwort(Array.Empty<int>());
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(ApiHandler handler)
    {
        Services.AddSingleton(ApiMit(handler));
        return MitDialogen<NachrichtVerfassen>();
    }

    private static void Fuellen(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut,
        string betreff = "Probe faellt aus", string text = "Die Probe entfaellt.")
    {
        cut.Find("input[name='betreff']").Change(betreff);
        // Ein MudTextField mit Lines rendert ein <textarea> - dort greift .Change, und der
        // Wert steht danach sowohl als Kindtext als auch im value-Attribut (in 4d gemessen).
        cut.Find("textarea[name='text']").Change(text);
    }

    private static void Waehle(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut, int zeile) =>
        cut.FindAll("tbody tr input[type='checkbox']")[zeile].Change(true);

    private static string PostRumpf(ApiHandler handler) =>
        handler.Anfragen.Single(x => x.V == HttpMethod.Post).R;

    [Test]
    public void Ohne_Empfaenger_ist_der_Senden_Knopf_gesperrt()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Fuellen(cut);

        var senden = cut.FindAll("button").First(b => b.TextContent.Contains("Senden"));
        Assert.That(senden.HasAttribute("disabled"), Is.True);
    }

    [Test]
    public void Ohne_Betreff_oder_Text_ist_der_Senden_Knopf_gesperrt()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Waehle(cut, 0);

        Assert.That(cut.FindAll("button").First(b => b.TextContent.Contains("Senden"))
            .HasAttribute("disabled"), Is.True);
    }

    /// Der gemessene Kern dieser Seite: `MudTable` reicht DIESELBE HashSet-Instanz zurueck.
    /// Ein `Clear()` samt `foreach` leerte die Auswahl bei jedem Klick.
    [Test]
    public void Ein_Haken_bleibt_stehen_und_ein_zweiter_Klick_nimmt_ihn_wieder_weg()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        Waehle(cut, 0);

        cut.WaitForState(() => cut.Markup.Contains("Empfänger (1 ausgewählt)"));
        // MudCheckBox schreibt `checked=""` nur bei true.
        Assert.That(cut.FindAll("tbody tr input[type='checkbox']")[0].HasAttribute("checked"), Is.True);

        cut.FindAll("tbody tr input[type='checkbox']")[0].Change(false);

        cut.WaitForState(() => cut.Markup.Contains("Empfänger (0 ausgewählt)"));
        Assert.That(cut.FindAll("tbody tr input[type='checkbox']")[0].HasAttribute("checked"), Is.False);
    }

    [Test]
    public void Zwei_Haken_stehen_nebeneinander()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        Waehle(cut, 0);
        Waehle(cut, 2);

        cut.WaitForState(() => cut.Markup.Contains("Empfänger (2 ausgewählt)"));
        var kaestchen = cut.FindAll("tbody tr input[type='checkbox']");
        Assert.Multiple(() =>
        {
            Assert.That(kaestchen[0].HasAttribute("checked"), Is.True);
            Assert.That(kaestchen[2].HasAttribute("checked"), Is.True);
            Assert.That(kaestchen[1].HasAttribute("checked"), Is.False);
        });
    }

    [Test]
    public void Ohne_E_Mail_Haken_geht_nur_PUSH_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Fuellen(cut);
        Waehle(cut, 0);

        cut.FindAll("button").First(b => b.TextContent.Contains("Senden")).Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Post));
        // Rumpf-Zusicherungen ASCII: "faellt", nicht "fällt" - JsonVertrag escapt Umlaute.
        Assert.That(PostRumpf(handler), Does.Contain("\"kanaele\":[\"PUSH\"]"));
    }

    [Test]
    public void Mit_E_Mail_Haken_gehen_PUSH_UND_EMAIL_hinaus()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Fuellen(cut);
        Waehle(cut, 0);
        cut.Find("input[name='per-email']").Change(true);

        cut.FindAll("button").First(b => b.TextContent.Contains("Senden")).Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Post));
        Assert.That(PostRumpf(handler), Does.Contain("\"kanaele\":[\"PUSH\",\"EMAIL\"]"));
    }

    [Test]
    public void Der_POST_Rumpf_traegt_genau_die_vier_Felder()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Fuellen(cut, "Betreff", "Text");
        Waehle(cut, 0);

        cut.FindAll("button").First(b => b.TextContent.Contains("Senden")).Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Post));
        // `Is.EqualTo` auf den GANZEN Rumpf: zugleich Anwesenheits- und
        // Abwesenheitszusicherung. Und die Pfadzusicherung dazu.
        Assert.Multiple(() =>
        {
            Assert.That(handler.Anfragen.Single(x => x.V == HttpMethod.Post).A, Is.EqualTo("/api/nachrichten"));
            Assert.That(PostRumpf(handler), Is.EqualTo(
                "{\"betreff\":\"Betreff\",\"text\":\"Text\",\"kanaele\":[\"PUSH\"],"
                + "\"empfaengerMitgliedIds\":[41]}"));
        });
    }

    [Test]
    public void Nach_dem_Senden_geht_es_auf_die_Detailseite_der_neuen_Nachricht()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Fuellen(cut);
        Waehle(cut, 0);

        cut.FindAll("button").First(b => b.TextContent.Contains("Senden")).Click();

        cut.WaitForState(() =>
            Services.GetRequiredService<NavigationManager>().Uri.EndsWith("/nachrichten/88"));
        Assert.Pass();
    }

    [Test]
    public void Waehrend_des_Sendens_heisst_der_Knopf_Wird_gesendet()
    {
        var handler = new ApiHandler { Bremse = new TaskCompletionSource() };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Fuellen(cut);
        Waehle(cut, 0);

        cut.FindAll("button").First(b => b.TextContent.Contains("Senden")).Click();

        // KEIN WaitFor…: Der Zustand ist jetzt da, weil `Senden()` unmittelbar nach
        // `sendet = true` ein `StateHasChanged()` ruft. Ohne das stuende hier "Senden".
        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Wird gesendet…"));
            // Der Kreisel kommt von `FormularSeite` selbst und war auch vorher da - beide
            // Nachweise stehen hier, damit die Sabotage "StateHasChanged streichen" den
            // Textteil trifft und nicht am Kreisel vorbeigeht.
            Assert.That(cut.FindAll("button[type='submit'] div.mud-progress-circular"),
                Has.Count.EqualTo(1));
        });

        handler.Bremse!.SetResult();
        cut.WaitForState(() =>
            Services.GetRequiredService<NavigationManager>().Uri.EndsWith("/nachrichten/88"));
    }

    [Test]
    public void Ohne_Empfaenger_sagt_die_Maske_welches_Feld_fehlt()
    {
        // Der gesperrte Knopf allein laesst offen, welches der drei Pflichtfelder fehlt.
        // Die Vorlage hat dafuer eine Feldmeldung.
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Fuellen(cut);

        Assert.That(cut.Find(".fs-keine-empfaenger").TextContent,
            Does.Contain("Bitte mindestens einen Empfänger auswählen."));

        Waehle(cut, 0);

        cut.WaitForState(() => cut.FindAll(".fs-keine-empfaenger").Count == 0);
        Assert.Pass();
    }

    [Test]
    public void Ein_ausgewaehlter_Empfaenger_ohne_Konto_wird_genannt()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        // Zeile 2 der Fixture ist Mitglied 42 - OHNE Benutzerkonto.
        Waehle(cut, 1);

        cut.WaitForState(() => cut.FindAll(".fs-ohne-konto").Count == 1);
        Assert.That(cut.Find(".fs-ohne-konto").TextContent,
            Does.Contain("Ein ausgewählter Empfänger hat kein Benutzerkonto"));
    }

    [Test]
    public void Ein_Empfaenger_MIT_Konto_loest_den_Hinweis_nicht_aus()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        Waehle(cut, 0);

        cut.WaitForState(() => cut.Markup.Contains("Empfänger (1 ausgewählt)"));
        Assert.That(cut.FindAll(".fs-ohne-konto"), Is.Empty);
    }

    [Test]
    public void Mit_E_Mail_Versand_verschwindet_der_Hinweis()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Waehle(cut, 1);
        cut.WaitForState(() => cut.FindAll(".fs-ohne-konto").Count == 1);

        cut.Find("input[name='per-email']").Change(true);

        cut.WaitForState(() => cut.FindAll(".fs-ohne-konto").Count == 0);
        Assert.Pass();
    }

    [Test]
    public void Alle_auswaehlen_nimmt_auch_die_Ausgetretenen()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Fuellen(cut);

        cut.FindAll("button").First(b => b.TextContent.Contains("Alle auswählen")).Click();
        cut.FindAll("button").First(b => b.TextContent.Contains("Senden")).Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Post));
        // "Alle auswaehlen" heisst ALLE - die Vorlage macht es genauso
        // (`mitglieder.map((m) => m.id)`, ohne Aktivitaetsfilter). Nur der
        // Schnellfilter "Alle aktiven" grenzt ein.
        Assert.That(PostRumpf(handler), Does.Contain("\"empfaengerMitgliedIds\":[41,42,43,44]"));
    }

    [Test]
    public void Keine_leert_die_Auswahl_wieder()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        cut.FindAll("button").First(b => b.TextContent.Contains("Alle auswählen")).Click();
        cut.WaitForState(() => cut.Markup.Contains("Empfänger (4 ausgewählt)"));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Keine").Click();

        cut.WaitForState(() => cut.Markup.Contains("Empfänger (0 ausgewählt)"));
        Assert.That(cut.FindAll("tbody tr input[type='checkbox']").Any(k => k.HasAttribute("checked")),
            Is.False);
    }

    [Test]
    public void Der_Schnellfilter_Alle_aktiven_laesst_die_Ausgetretenen_weg()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Fuellen(cut);

        cut.FindAll("button").First(b => b.TextContent.Contains("Alle aktiven")).Click();
        cut.FindAll("button").First(b => b.TextContent.Contains("Senden")).Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Post));
        // Mitglied 44 ist ausgetreten.
        Assert.That(PostRumpf(handler), Does.Contain("\"empfaengerMitgliedIds\":[41,42,43]"));
    }

    [Test]
    public void Ein_Registerfilter_ergaenzt_die_Auswahl_statt_sie_zu_ersetzen()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Fuellen(cut);

        // Erst von Hand Mitglied 43 waehlen (dritte Zeile) …
        Waehle(cut, 2);
        // … dann Register 62 (Trommel) ergaenzen - dort haengt Mitglied 42.
        Klappliste(cut, "filter-register", "Trommel");

        cut.FindAll("button").First(b => b.TextContent.Contains("Senden")).Click();
        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Post));

        Assert.That(PostRumpf(handler), Does.Contain("\"empfaengerMitgliedIds\":[42,43]"));
    }

    [Test]
    public void Derselbe_Schnellfilter_zweimal_schickt_keine_Id_doppelt()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Fuellen(cut);

        // Zweimal dasselbe Register - `CreateNachrichtDto.EmpfaengerMitgliedIds` traegt
        // [ArrayEindeutig], eine doppelte Id waere 400.
        Klappliste(cut, "filter-register", "Trommel");
        Klappliste(cut, "filter-register", "Trommel");

        cut.FindAll("button").First(b => b.TextContent.Contains("Senden")).Click();
        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Post));

        Assert.That(PostRumpf(handler), Does.Contain("\"empfaengerMitgliedIds\":[42]"));
    }

    /// **Die Wirkung, nicht der Rumpf.** Befund K-2 der Modulpruefung: Die drei
    /// Schnellfiltertests sichern ausschliesslich den POST-Rumpf zu, und der ist bei einer
    /// Aenderung in place identisch - `auswahl` traegt dieselbe MENGE. Ob nach einem
    /// Schnellfilter die HAKEN in der Tabelle stehen, pruefte bis hierher kein Test.
    ///
    /// **Gemessen in der Korrekturrunde, und das Ergebnis gehoert hierher:** Mit der
    /// verbotenen Machart (`foreach (…) auswahl.Add(…)` in derselben Instanz) bleibt auch
    /// dieser Test GRUEN. Grund: `MudTable` bekommt die Instanz der Seite selbst, und die
    /// Zeilen leiten ihren Haken bei jedem Rendervorgang aus ihr ab - eine Aenderung in
    /// place ist unter MudBlazor 9.9.0 also nicht beobachtbar. (Gegenprobe: Gibt man
    /// `MudTable` statt der Instanz eine KOPIE, laeuft das Rendern in eine Endlosschleife -
    /// die Referenz ist die Verdrahtung, nicht nur eine Bequemlichkeit.)
    ///
    /// Der Test bleibt trotzdem: Er haelt die WIRKUNG fest, die der Aufgabentext als den
    /// Kern dieser Seite fuehrt - und er faengt jede Machart, die die Auswahl ersetzt statt
    /// sie zu ergaenzen, unabhaengig davon, ob der Rumpf noch stimmt. Was er NICHT
    /// leistet: die Referenzregel an `Ergaenzen` verriegeln. Die haengt an dem Kommentar
    /// am Feld `auswahl` und an MudBlazors Verhalten, nicht an einer messbaren Wirkung.
    [Test]
    public void Nach_einem_Schnellfilter_stehen_die_Haken_in_der_Tabelle()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        // Erst von Hand Mitglied 43 (dritte Zeile) …
        Waehle(cut, 2);
        cut.WaitForState(() => cut.Markup.Contains("Empfänger (1 ausgewählt)"));
        // … dann Register 62 (Trommel) ergaenzen - dort haengt Mitglied 42 (zweite Zeile).
        Klappliste(cut, "filter-register", "Trommel");
        cut.WaitForState(() => cut.Markup.Contains("Empfänger (2 ausgewählt)"));

        var kaestchen = cut.FindAll("tbody tr input[type='checkbox']");
        Assert.Multiple(() =>
        {
            // MudCheckBox schreibt `checked=""` nur bei true.
            Assert.That(kaestchen[1].HasAttribute("checked"), Is.True, "der vom Filter ergaenzte Empfaenger");
            Assert.That(kaestchen[2].HasAttribute("checked"), Is.True, "der von Hand gewaehlte Empfaenger");
            // Abwesenheitsprobe: Der Filter nimmt nicht einfach alle.
            Assert.That(kaestchen[0].HasAttribute("checked"), Is.False);
            Assert.That(kaestchen[3].HasAttribute("checked"), Is.False);
        });
    }

    /// Befund K-3: Die Vorlage sperrt das Terminfeld, solange die Zusagen laufen
    /// (`<select … disabled={laedtTermin}>`); die Portierung veraenderte nur die
    /// Beschriftung. Zwei rasch hintereinander gewaehlte Termine stiessen damit zwei
    /// Abfragen an, deren Reihenfolge nicht festliegt.
    [Test]
    public void Waehrend_die_Zusagen_laden_ist_das_Terminfeld_gesperrt()
    {
        var handler = new ApiHandler { ZusagenBremse = new TaskCompletionSource() };
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        // Nicht ueber `Klappliste`: Die wartet auf die geschlossene Klappliste, und hier
        // haengt die Antwort absichtlich noch.
        cut.Find("input[name='filter-termin']").Input(" ");
        cut.WaitForState(() => cut.FindAll("div.mud-popover div.mud-list-item").Any(e => e.TextContent.Contains("Osterumzug")));
        cut.FindAll("div.mud-popover div.mud-list-item").First(e => e.TextContent.Contains("Osterumzug")).Click();

        cut.WaitForState(() => cut.FindAll("input[name='filter-termin']").Any(i => i.HasAttribute("disabled")));
        // Der Ladehinweis steht auch im Klartext daneben - Zustand nie allein ueber ein
        // Attribut.
        Assert.That(cut.Markup, Does.Contain("Wird geladen…"));

        handler.ZusagenBremse!.SetResult();

        // Und danach ist es wieder bedienbar - sonst waere die Sperre eine Sackgasse.
        cut.WaitForState(() => cut.FindAll("input[name='filter-termin']").All(i => !i.HasAttribute("disabled")));
    }

    [Test]
    public void Der_Terminfilter_nimmt_nur_die_Zugesagten()
    {
        var handler = new ApiHandler();
        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        Fuellen(cut);

        Klappliste(cut, "filter-termin", "Osterumzug");

        cut.WaitForState(() => handler.Anfragen.Any(x => x.A == "/api/termine/84/zusagen"));
        cut.FindAll("button").First(b => b.TextContent.Contains("Senden")).Click();
        cut.WaitForState(() => handler.Anfragen.Any(x => x.V == HttpMethod.Post));

        Assert.Multiple(() =>
        {
            // Pfadzusicherung auf 84 - nicht 1 und nicht irgendeine.
            Assert.That(handler.Anfragen.Select(x => x.A), Does.Contain("/api/termine/84/zusagen"));
            // 42 hat zugesagt, 43 hat abgesagt.
            Assert.That(PostRumpf(handler), Does.Contain("\"empfaengerMitgliedIds\":[42]"));
        });
    }

    [Test]
    public void Eine_stillgelegte_Probenreihe_steht_nicht_zur_Wahl()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        cut.Find("input[name='filter-probenreihe']").Input(" ");
        cut.WaitForState(() => cut.FindAll("div.mud-popover div.mud-list-item").Count >= 1);

        var texte = cut.FindAll("div.mud-popover div.mud-list-item").Select(e => e.TextContent).ToList();
        // Abwesenheitszusicherung - nachgewiesen ueber die Sabotage "das .Where(p => p.Aktiv)
        // streichen".
        Assert.Multiple(() =>
        {
            Assert.That(texte.Any(t => t.Contains("Anfänger")), Is.True);
            Assert.That(texte.Any(t => t.Contains("Alte Reihe")), Is.False);
        });
    }

    [Test]
    public void Faellt_die_Mitgliederliste_aus_sagt_die_Seite_es()
    {
        var handler = new ApiHandler();
        handler.Fallen.Add("/api/mitglieder");

        var cut = Seite(handler);

        // KEIN `Notfalls` an dieser Stelle: Sie ist die Hauptliste des Formulars.
        cut.WaitForState(() => cut.FindAll("div[role='alert']").Count >= 1);
        Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden."));
    }

    [Test]
    public void Faellt_ein_Nachschlagewerk_der_Schnellfilter_aus_bleibt_die_Seite_bedienbar()
    {
        var handler = new ApiHandler();
        handler.Fallen.Add("/api/probenreihen");

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);
        cut.WaitForState(() => cut.Markup.Contains("Die Schnellfilter stehen deshalb nicht zur Verfügung"));

        Assert.Multiple(() =>
        {
            // Ein Satz, kein stumm leeres Feld - und die Servermeldung steht davor, statt
            // ersetzt zu werden. Der Handler wirft hier eine HttpRequestException, also
            // greift der allgemeine Text des Ladehelfers.
            Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden."));
            // Und die Empfaengerliste steht trotzdem.
            Assert.That(cut.FindAll("tbody tr input[type='checkbox']"), Has.Count.EqualTo(4));
        });
    }

    [Test]
    public void Die_Seite_bietet_keine_Anhangsauswahl_an()
    {
        var cut = Seite(new ApiHandler());
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 4);

        // Abwesenheitszusicherung: `CreateNachrichtDto` hat kein Anhangsfeld - die drei
        // Anhangsfelder des Lese-DTO fuellt nur der Server. Nachgewiesen ueber die
        // Sabotage "ein MudFileUpload ergaenzen".
        Assert.That(cut.FindAll("input[type='file']"), Is.Empty);
    }

    /// Ein Eintrag aus der Klappliste eines `Auswahlfeld`s. `.Input(" ")`, weil es am
    /// MudAutocomplete kein `onchange` gibt und `.Input("")` an einem nie beschriebenen
    /// Feld nichts oeffnet. Gesucht wird in `div.mud-popover div.mud-list-item` - die
    /// Eintraege liegen im Popover, nicht in einem `li`.
    private static void Klappliste(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut,
        string feldname, string eintrag)
    {
        cut.Find($"input[name='{feldname}']").Input(" ");
        cut.WaitForState(() => cut.FindAll("div.mud-popover div.mud-list-item").Any(e => e.TextContent.Contains(eintrag)));
        cut.FindAll("div.mud-popover div.mud-list-item").First(e => e.TextContent.Contains(eintrag)).Click();
        // Warten, bis die Klappliste wieder zu ist: Der Klick stoesst zwei Rendervorgaenge
        // an (die Auswahl waechst, das Auswahlfeld setzt seinen Text zurueck), und dabei
        // bekommen alle nachfolgenden Elemente neue Ereignis-Ids. Wer gleich danach den
        // Senden-Knopf sucht, greift die alte Id ab - bUnit meldet dann
        // `UnknownEventHandlerIdException`. Nur eine Warte-, keine Pruefzeile.
        cut.WaitForState(() => cut.FindAll("div.mud-popover-open").Count == 0);
    }
}
