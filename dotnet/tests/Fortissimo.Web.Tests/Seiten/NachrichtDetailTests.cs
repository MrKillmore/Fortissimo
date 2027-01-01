using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Nachrichten;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Die Leseansicht einer versendeten Nachricht samt Nachfragetakt.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class NachrichtDetailTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        /// Der Takt schreibt aus dem Renderer-Thread, der Test liest aus seinem eigenen -
        /// deshalb eine Momentaufnahme unter Schloss statt der blanken Liste. Ohne das
        /// stuerbe ein `Count(...)` gelegentlich mit "Collection was modified".
        private readonly object schloss = new();
        private readonly List<(HttpMethod V, string A)> anfragen = [];
        private int nachrichtAbfragen;

        public IReadOnlyList<(HttpMethod V, string A)> Anfragen
        {
            get { lock (schloss) return anfragen.ToList(); }
        }

        public HashSet<string> Fallen { get; } = [];

        /// Die Abfrage der Nachricht **ab dieser Nummer** scheitert - die erste laeuft
        /// durch, der Nachfragetakt faellt aus. `Fallen` reicht dafuer nicht: Es laesst
        /// schon den ERSTEN Ladevorgang scheitern, und dann steht ohnehin nichts auf der
        /// Seite, das stehenbleiben koennte.
        public int AusfallAbAbfrage { get; set; } = int.MaxValue;

        /// Die Antworten der Reihe nach: Der erste GET liefert die erste Fassung, der
        /// zweite die zweite. So laesst sich zusichern, dass der Takt WIRKLICH nachfragt -
        /// ein Handler mit einer festen Antwort waere in beide Richtungen gruen.
        public Queue<NachrichtDto> Fassungen { get; } = new();

        /// Gesetzt: Jede Abfrage der Nachricht **ab der zweiten** haengt, bis der Test sie
        /// freigibt. Nur so laesst sich beobachten, was WAEHREND einer Nachfrage auf dem
        /// Schirm steht.
        ///
        /// Abweichung vom Plan, mit Grund: Der Plan setzte die Bremse erst nach dem ersten
        /// Laden, damit dieses durchlaeuft. Bei einem Takt von 10 ms ist das ein Wettlauf -
        /// die zweite Abfrage kann laengst gelaufen sein. Die Zaehlung im Handler macht
        /// dasselbe deterministisch: Die Bremse steht schon vor dem ersten Rendern, greift
        /// aber erst ab der zweiten Abfrage.
        public TaskCompletionSource? Bremse { get; set; }

        /// Dasselbe fuer den erneuten Versand - der eigene Pfad braucht eine eigene Bremse,
        /// sonst liesse sich "Wird erneut gesendet…" nicht festhalten.
        public TaskCompletionSource? ErneutBremse { get; set; }

        public (HttpStatusCode Stand, string Meldung)? ErneutFehler { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            var pfad = a.RequestUri!.PathAndQuery;
            lock (schloss) anfragen.Add((a.Method, pfad));
            if (Fallen.Any(f => pfad.Contains(f))) throw new HttpRequestException("Verbindung fehlgeschlagen");

            // `async` und deshalb OHNE `Task.FromResult` - die Bremsen brauchen ein `await`.
            if (pfad.EndsWith("/erneut-senden"))
            {
                if (ErneutBremse is { } eb) await eb.Task;
                if (ErneutFehler is { } f)
                    return new HttpResponseMessage(f.Stand)
                    {
                        Content = JsonContent.Create(
                            new { statusCode = (int)f.Stand, message = f.Meldung, error = "Conflict" },
                            options: JsonVertrag.Optionen),
                    };
                // 202 Accepted mit LEEREM Rumpf - genau wie der Controller.
                return new HttpResponseMessage(HttpStatusCode.Accepted);
            }
            if (pfad.StartsWith("/api/mitglieder")) return Antwort(Mitglieder);

            int nummer;
            lock (schloss) nummer = ++nachrichtAbfragen;
            if (nummer >= AusfallAbAbfrage) throw new HttpRequestException("Verbindung fehlgeschlagen");
            if (Bremse is { } b && nummer >= 2) await b.Task;
            NachrichtDto fassung;
            // Die letzte Fassung bleibt stehen, wenn die Warteschlange leer laeuft.
            lock (schloss) fassung = Fassungen.Count > 1 ? Fassungen.Dequeue() : Fassungen.Peek();
            return Antwort(fassung);
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    /// Zwei Mitglieder mit Namen, eines davon taucht in den Zustellungen NICHT auf -
    /// so faellt eine vertauschte Aufloesung auf. Keine Id ist 1.
    private static readonly List<MitgliedDto> Mitglieder =
    [
        M(41, "Anna", "Meier"),
        M(42, "Bert", "Kolb"),
    ];

    private static MitgliedDto M(int id, string vorname, string nachname) =>
        new(id, $"M-{id:000}", 2, vorname, nachname, 3,
            new DateTime(1994, 7, 2, 0, 0, 0, DateTimeKind.Utc), null, null, null, null,
            $"m{id}@example.org", 6, new DateTime(2015, 3, 1, 0, 0, 0, DateTimeKind.Utc), null,
            62, 300 + id,
            new DateTime(2015, 3, 1, 0, 0, 0, DateTimeKind.Utc), true, true, null, null, null, false,
            [], [new ProbenreiheZeileDto(id, 71)]);

    private static NachrichtZustellungDto Z(int id, int mitgliedId, ZustellStatus status,
        string? adresse = "anna@example.org", string? fehlertext = null) =>
        new(id, 77, mitgliedId, NachrichtKanal.EMAIL, adresse, status, fehlertext,
            new DateTime(2026, 4, 1, 10, 15, 0, DateTimeKind.Utc),
            new DateTime(2026, 4, 1, 10, 0, 0, DateTimeKind.Utc));

    private static NachrichtDto Nachricht(List<NachrichtZustellungDto> zustellungen,
        List<NachrichtEmpfaengerDto>? empfaenger = null) => new(
        77, "Probe faellt aus", "Die Probe entfaellt.\nNaechste Woche wie gewohnt.",
        [NachrichtKanal.PUSH, NachrichtKanal.EMAIL], 21,
        new DateTime(2026, 3, 31, 23, 30, 0, DateTimeKind.Utc),
        new DateTime(2026, 3, 31, 23, 30, 5, DateTimeKind.Utc), null, null, null, null,
        empfaenger ?? [new(101, 77, 41), new(102, 77, 42)],
        zustellungen);

    private IRenderedComponent<NachrichtDetail> Seite(ApiHandler handler, int takt = 10, int ende = 10_000)
    {
        Services.AddSingleton(ApiMit(handler));
        return Render<NachrichtDetail>(p => p
            .Add(x => x.Id, 77)
            .Add(x => x.NachfrageMs, takt)
            .Add(x => x.NachfrageEndeMs, ende));
    }

    /// `WaitForState` prueft nur nach einem Rendervorgang. Eine Wirkung **neben** dem
    /// Renderbaum - hier: ein Zaehler in der Attrappe, waehrend die Abfrage haengt - loest
    /// keinen aus, und `WaitForState` liefe in die Zeitgrenze. Deshalb eine eigene
    /// Warteschleife (dritte Regel der Testbasis).
    private static void WarteBis(Func<bool> bedingung, string was, int ms = 5000)
    {
        var ende = DateTime.UtcNow.AddMilliseconds(ms);
        while (!bedingung() && DateTime.UtcNow < ende) Thread.Sleep(5);
        Assert.That(bedingung(), Is.True, $"Trat nicht ein: {was}");
    }

    private static int Abfragen(ApiHandler handler) =>
        handler.Anfragen.Count(x => x.A == "/api/nachrichten/77");

    [Test]
    public void Kopf_Text_und_Empfaenger_stehen_da()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.GESENDET)]));

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("h1").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent, Is.EqualTo("Probe faellt aus"));
            Assert.That(cut.Markup, Does.Contain("Push, E-Mail · versendet am 01.04.2026"));
            Assert.That(cut.Find(".fs-nachrichtentext").TextContent, Does.Contain("Naechste Woche wie gewohnt."));
            Assert.That(cut.Markup, Does.Contain("Empfänger (2)"));
            Assert.That(cut.Markup, Does.Contain("Anna Meier").And.Contain("Bert Kolb"));
            // Pfadzusicherung (Regel 9): 77, nicht 1.
            Assert.That(handler.Anfragen.Any(x => x.A == "/api/nachrichten/77"), Is.True);
        });
    }

    [Test]
    public void Ohne_Zustellungen_heisst_es_nur_ueber_das_Postfach()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([]));

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("h1").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Nur über das Postfach zugestellt."));
            Assert.That(cut.FindAll("div[role='meter']"), Is.Empty);
            Assert.That(cut.Markup, Does.Not.Contain("E-Mail-Versand"));
        });
    }

    [Test]
    public void Der_Fortschrittsbalken_zeigt_den_Anteil_und_nennt_ihn_im_Klartext()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([
            Z(1, 41, ZustellStatus.GESENDET), Z(2, 42, ZustellStatus.KEINE_ADRESSE, adresse: null),
            Z(3, 41, ZustellStatus.FEHLGESCHLAGEN, fehlertext: "550 unbekannt"),
            Z(4, 42, ZustellStatus.OFFEN)]));

        var cut = Seite(handler, takt: 100_000);   // Takt praktisch aus - hier zaehlt der Stand
        cut.WaitForState(() => cut.FindAll("div[role='meter']").Count == 1);

        var meter = cut.Find("div[role='meter']");
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".fs-zustellstand").TextContent.Trim(), Is.EqualTo("1 von 4 zugestellt"));
            Assert.That(cut.Markup, Does.Contain("1 fehlgeschlagen").And.Contain("1 ohne Adresse"));
            // KEINE_ADRESSE zaehlt als abgeschlossen: 3 von 4 = 75 %.
            Assert.That(meter.GetAttribute("aria-valuenow"), Is.EqualTo("3"));
            Assert.That(meter.GetAttribute("aria-valuemax"), Is.EqualTo("4"));
            Assert.That(meter.QuerySelector(".fs-balken-fuellung")!.GetAttribute("style"),
                Is.EqualTo("width:75%"));
        });
    }

    [Test]
    public void Das_Zustellprotokoll_nennt_Adresse_Stand_Zeitpunkt_und_Fehlertext()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([
            Z(3, 41, ZustellStatus.FEHLGESCHLAGEN, fehlertext: "550 unbekannter Empfaenger")]));

        var cut = Seite(handler, takt: 100_000);
        cut.WaitForState(() => cut.FindAll("li.fs-zustellzeile").Count == 1);

        var zeile = cut.Find("li.fs-zustellzeile").TextContent;
        Assert.Multiple(() =>
        {
            Assert.That(zeile, Does.Contain("Anna Meier"));
            Assert.That(zeile, Does.Contain("anna@example.org"));
            Assert.That(zeile, Does.Contain("fehlgeschlagen"));
            // 10:15 UTC ist in Berlin 12:15 (Sommerzeit) - ein Zeitstempel, kein Kalendertag.
            Assert.That(zeile, Does.Contain("12:15"));
            Assert.That(cut.Find(".fs-fehlertext").TextContent, Does.Contain("550 unbekannter Empfaenger"));
        });
    }

    [Test]
    public void Weniger_Zustellzeilen_als_Empfaenger_werden_erklaert()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.GESENDET)]));   // 1 Zeile, 2 Empfaenger

        var cut = Seite(handler, takt: 100_000);
        cut.WaitForState(() => cut.FindAll("li.fs-zustellzeile").Count == 1);

        // In zwei Stuecken, weil der Satz im Markup ueber drei Zeilen laeuft und der
        // Zeilenumbruch mit im TextContent steht.
        var text = cut.Find(".fs-geteilte-adresse").TextContent;
        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("Hier stehen weniger Zeilen als Empfänger"));
            Assert.That(text, Does.Contain("Jede Adresse wird nur einmal"));
            Assert.That(text, Does.Contain("die Erziehungsberechtigten."));
        });
    }

    [Test]
    public void Gleich_viele_Zustellzeilen_wie_Empfaenger_bekommen_keine_Erklaerung()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([
            Z(1, 41, ZustellStatus.GESENDET), Z(2, 42, ZustellStatus.GESENDET)]));

        var cut = Seite(handler, takt: 100_000);
        cut.WaitForState(() => cut.FindAll("li.fs-zustellzeile").Count == 2);

        // Abwesenheitszusicherung - Sabotage in Schritt 7.
        Assert.That(cut.FindAll(".fs-geteilte-adresse"), Is.Empty);
    }

    [Test]
    public void Solange_etwas_offen_ist_wird_nachgefragt()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.OFFEN)]));
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.GESENDET)]));

        var cut = Seite(handler, takt: 10);

        cut.WaitForState(() => cut.Markup.Contains("1 von 1 zugestellt"), TimeSpan.FromSeconds(5));
        Assert.That(Abfragen(handler), Is.GreaterThanOrEqualTo(2));
    }

    [Test]
    public void Waehrend_der_Nachfrage_bleibt_die_Seite_stehen()
    {
        // Befund S3-3: Ein Takt, der alle zwei Sekunden `laeuft = true` setzt, blendet die
        // ganze Seite aus und wieder ein. `Laden(still: true)` tut es nicht.
        //
        // Der Handler HAELT die zweite Abfrage an - nur so laesst sich der Zwischenzustand
        // ueberhaupt beobachten (Regel 6 der Testbasis).
        var handler = new ApiHandler { Bremse = new TaskCompletionSource() };
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.OFFEN)]));
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.GESENDET)]));

        var cut = Seite(handler, takt: 10);
        cut.WaitForState(() => cut.FindAll("li.fs-zustellzeile").Count == 1);

        // Eigene Warteschleife statt `WaitForState`: Die haengende zweite Abfrage loest
        // keinen Rendervorgang aus (dritte Regel der Testbasis).
        WarteBis(() => Abfragen(handler) >= 2, "zweite Abfrage abgeschickt");

        // JETZT haengt die zweite Abfrage. Der Inhalt muss trotzdem stehen.
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("h1"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("li.fs-zustellzeile"), Has.Count.EqualTo(1));
            // `Ladezustand.Laeuft` rendert `div[role='status']` mit einem
            // MudProgressLinear - genau das darf beim Nachfragen NICHT erscheinen.
            Assert.That(cut.FindAll("div[role='status'] div.mud-progress-linear"), Is.Empty);
        });

        handler.Bremse!.SetResult();
        handler.Bremse = null;
    }

    [Test]
    public void Ist_nichts_mehr_offen_hoert_das_Nachfragen_auf()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.GESENDET)]));

        var cut = Seite(handler, takt: 10);
        cut.WaitForState(() => cut.FindAll("li.fs-zustellzeile").Count == 1);
        var nachErstemLaden = Abfragen(handler);

        // Fuenfzig Takte lang Ruhe - waere der Takt gelaufen, staenden hier Dutzende mehr.
        Thread.Sleep(500);

        Assert.That(Abfragen(handler), Is.EqualTo(nachErstemLaden));
    }

    [Test]
    public void Nach_der_Frist_gibt_die_Seite_auf_und_sagt_es()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.OFFEN)]));

        var cut = Seite(handler, takt: 10, ende: 30);

        cut.WaitForState(() => cut.FindAll(".fs-aufgegeben").Count == 1, TimeSpan.FromSeconds(5));
        var nachAufgabe = Abfragen(handler);
        Assert.That(cut.Find(".fs-aufgegeben").TextContent,
            Does.Contain("Versand unvollständig — es sind noch 1 Zustellungen offen."));

        // Und danach wirklich Ruhe.
        Thread.Sleep(300);
        Assert.That(Abfragen(handler), Is.EqualTo(nachAufgabe));
    }

    [Test]
    public void Der_Knopf_Erneut_senden_steht_nur_bei_fehlgeschlagenen_Zustellungen()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.GESENDET)]));

        var cut = Seite(handler, takt: 100_000);
        cut.WaitForState(() => cut.FindAll("li.fs-zustellzeile").Count == 1);

        // Abwesenheitszusicherung - Sabotage in Schritt 7.
        Assert.That(cut.FindAll("button.fs-erneut-senden"), Is.Empty);
    }

    [Test]
    public void Erneut_senden_stoesst_den_Versand_an_und_laedt_neu()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([Z(3, 41, ZustellStatus.FEHLGESCHLAGEN, fehlertext: "550")]));
        handler.Fassungen.Enqueue(Nachricht([Z(3, 41, ZustellStatus.GESENDET)]));

        var cut = Seite(handler, takt: 100_000);
        cut.WaitForState(() => cut.FindAll("button.fs-erneut-senden").Count == 1);

        cut.Find("button.fs-erneut-senden").Click();

        cut.WaitForState(() => handler.Anfragen.Any(x => x.A == "/api/nachrichten/77/erneut-senden"));
        cut.WaitForState(() => cut.Markup.Contains("1 von 1 zugestellt"));
        Assert.Multiple(() =>
        {
            // Pfadzusicherung (Regel 9): 77, nicht 1. Und POST, nicht GET.
            Assert.That(handler.Anfragen.Single(x => x.A.EndsWith("/erneut-senden")).V, Is.EqualTo(HttpMethod.Post));
            // Der leere 202-Rumpf darf NICHT deserialisiert werden - taete er es, waere der
            // Test hier mit einer JsonException rot.
            Assert.That(cut.FindAll("div[role='alert']"), Is.Empty);
        });
    }

    [Test]
    public void Waehrend_des_erneuten_Sendens_heisst_der_Knopf_anders()
    {
        // Anhaltbares Laden auf dem /erneut-senden-Pfad, wie in NachrichtVerfassenTests:
        // Ein sofort antwortender Handler macht den Zwischenzustand unbeobachtbar.
        var handler = new ApiHandler { ErneutBremse = new TaskCompletionSource() };
        handler.Fassungen.Enqueue(Nachricht([Z(3, 41, ZustellStatus.FEHLGESCHLAGEN, fehlertext: "550")]));
        handler.Fassungen.Enqueue(Nachricht([Z(3, 41, ZustellStatus.GESENDET)]));

        var cut = Seite(handler, takt: 100_000);
        cut.WaitForState(() => cut.FindAll("button.fs-erneut-senden").Count == 1);

        cut.Find("button.fs-erneut-senden").Click();

        // KEIN WaitFor…: Der Zustand ist jetzt da. `ErneutSenden` kehrt unvollendet zurueck,
        // und ComponentBase rendert genau deshalb einmal nach - die Aufschrift wechselt im
        // eigenen Markup dieser Seite, ein eigenes StateHasChanged braucht es nicht (S1-3
        // trifft diesen Fall nicht).
        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("Wird erneut gesendet…"));
            Assert.That(cut.Find("button.fs-erneut-senden").HasAttribute("disabled"), Is.True);
        });

        handler.ErneutBremse!.SetResult();
        cut.WaitForState(() => cut.Markup.Contains("1 von 1 zugestellt"));
        Assert.That(cut.Markup, Does.Not.Contain("Wird erneut gesendet…"));
    }

    [Test]
    public void Ein_erneuter_Versand_setzt_die_Frist_zurueck()
    {
        // Sabotageprobe 3 des Plans braucht einen eigenen Test: Nach Ablauf der Frist steht
        // "Versand unvollstaendig" da. Wer dann erneut sendet, bekommt eine neue Uhr - sonst
        // bliebe die Meldung stehen und der Takt liefe nie wieder an.
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([
            Z(1, 41, ZustellStatus.OFFEN), Z(3, 42, ZustellStatus.FEHLGESCHLAGEN, fehlertext: "550")]));

        var cut = Seite(handler, takt: 10, ende: 30);
        cut.WaitForState(() => cut.FindAll(".fs-aufgegeben").Count == 1, TimeSpan.FromSeconds(5));

        // Ab jetzt antwortet der Server mit einem abgeschlossenen Versand.
        handler.Fassungen.Enqueue(Nachricht([
            Z(1, 41, ZustellStatus.GESENDET), Z(3, 42, ZustellStatus.GESENDET)]));

        cut.Find("button.fs-erneut-senden").Click();

        cut.WaitForState(() => cut.Markup.Contains("2 von 2 zugestellt"), TimeSpan.FromSeconds(5));
        Assert.That(cut.FindAll(".fs-aufgegeben"), Is.Empty);
    }

    [Test]
    public void Ein_abgelehnter_erneuter_Versand_zeigt_die_Servermeldung()
    {
        var handler = new ApiHandler
        {
            ErneutFehler = (HttpStatusCode.Conflict, "Der Versand dieser Nachricht läuft bereits."),
        };
        handler.Fassungen.Enqueue(Nachricht([Z(3, 41, ZustellStatus.FEHLGESCHLAGEN)]));

        var cut = Seite(handler, takt: 100_000);
        cut.WaitForState(() => cut.FindAll("button.fs-erneut-senden").Count == 1);

        cut.Find("button.fs-erneut-senden").Click();

        cut.WaitForState(() => cut.FindAll("div[role='alert']").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("div[role='alert']").TextContent,
                Does.Contain("Der Versand dieser Nachricht läuft bereits."));
            // Die Seite steht weiter - der Fehler ersetzt sie nicht.
            Assert.That(cut.FindAll("li.fs-zustellzeile"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Faellt_die_Mitgliederliste_aus_steht_die_Id_statt_des_Namens()
    {
        var handler = new ApiHandler();
        handler.Fallen.Add("/api/mitglieder");
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.GESENDET)]));

        var cut = Seite(handler, takt: 100_000);
        cut.WaitForState(() => cut.FindAll("li.fs-zustellzeile").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Contain("#41"));
            Assert.That(cut.FindAll("div[role='alert']"), Is.Empty);
        });
    }

    [Test]
    public void Faellt_die_Nachricht_aus_meldet_die_Seite_es()
    {
        var handler = new ApiHandler();
        handler.Fallen.Add("/api/nachrichten/77");
        handler.Fassungen.Enqueue(Nachricht([]));

        var cut = Seite(handler, takt: 100_000);

        cut.WaitForState(() => cut.FindAll("div[role='alert']").Count == 1);
        Assert.That(cut.Find("div[role='alert']").TextContent,
            Does.Contain("Die Daten konnten nicht geladen werden."));
    }

    /// Befund K-1 der Modulpruefung: `<Ladezustand>` rendert seinen Fehlerzweig STATT des
    /// Inhalts. Faellt eine Abfrage des Nachfragetakts aus - ein Netzwerkhuepfer, ein
    /// Neustart des Backends -, verschwand damit die ganze Seite und wurde durch eine rote
    /// Meldung ersetzt; bei anhaltender Stoerung dauerhaft, samt dem Knopf
    /// "Fehlgeschlagene erneut senden". Die Vorlage zeigt die Fehlerseite nur, solange
    /// noch nichts geladen ist, und schreibt den Fehler sonst NEBEN den stehenden Inhalt.
    ///
    /// Der Test misst genau das, was der Pruefer gemessen hat: `h1` und
    /// `li.fs-zustellzeile` standen bei fehlschlagender zweiter Abfrage auf 0.
    [Test]
    public void Ein_Ausfall_waehrend_des_Nachfragetakts_laesst_die_Seite_stehen()
    {
        var handler = new ApiHandler();
        // Eine OFFENE Zustellung, sonst laeuft der Takt gar nicht erst los.
        handler.Fassungen.Enqueue(Nachricht([
            Z(1, 41, ZustellStatus.OFFEN), Z(2, 42, ZustellStatus.FEHLGESCHLAGEN, fehlertext: "550 unbekannt")]));
        handler.AusfallAbAbfrage = 2;

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll("h1").Count == 1);
        WarteBis(() => Abfragen(handler) >= 2, "die zweite Abfrage");
        cut.WaitForState(() => cut.FindAll(".fs-nachladefehler").Count == 1);

        Assert.Multiple(() =>
        {
            // Der Kopf steht noch da …
            Assert.That(cut.FindAll("h1"), Has.Count.EqualTo(1));
            Assert.That(cut.Find("h1").TextContent, Is.EqualTo("Probe faellt aus"));
            // … und das Zustellprotokoll auch (zwei Zeilen, wie geladen).
            Assert.That(cut.FindAll("li.fs-zustellzeile"), Has.Count.EqualTo(2));
            // Ebenso der Text, die Empfaengerliste und der Weg, etwas dagegen zu tun.
            Assert.That(cut.FindAll(".fs-nachrichtentext"), Has.Count.EqualTo(1));
            Assert.That(cut.Markup, Does.Contain("Anna Meier").And.Contain("Bert Kolb"));
            Assert.That(cut.FindAll("button.fs-erneut-senden"), Has.Count.EqualTo(1));
            // Und die Stoerung wird trotzdem gemeldet - nur eben daneben.
            Assert.That(cut.Find(".fs-nachladefehler").TextContent,
                Does.Contain("Die Daten konnten nicht geladen werden.")
                    .And.Contain("zuletzt bekannte Stand"));
        });
    }

    /// Erholt sich die Stoerung, verschwindet die Meldung wieder - sonst stuende sie bis
    /// zum naechsten Seitenwechsel da und behauptete einen Fehler, den es nicht mehr gibt.
    [Test]
    public void Nach_einer_ueberstandenen_Stoerung_verschwindet_die_Meldung_wieder()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.OFFEN)]));
        handler.AusfallAbAbfrage = 2;

        var cut = Seite(handler);
        cut.WaitForState(() => cut.FindAll(".fs-nachladefehler").Count == 1);

        // Die Stoerung ist vorbei - der naechste Takt greift wieder durch.
        handler.AusfallAbAbfrage = int.MaxValue;

        cut.WaitForState(() => cut.FindAll(".fs-nachladefehler").Count == 0);
        Assert.That(cut.FindAll("h1"), Has.Count.EqualTo(1));
    }

    [Test]
    public void Die_Seite_bietet_kein_Bearbeiten_und_kein_Loeschen_an()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.GESENDET)]));

        var cut = Seite(handler, takt: 100_000);
        cut.WaitForState(() => cut.FindAll("li.fs-zustellzeile").Count == 1);

        // Abwesenheitszusicherung (Regel 7): Es gibt weder PATCH noch DELETE. Der einzige
        // Knopf ist "Zur Liste". Sabotage in Schritt 7.
        var knoepfe = cut.FindAll("button, a.mud-button-root").Select(k => k.TextContent.Trim()).ToList();
        Assert.That(knoepfe.Any(k => k.Contains("Löschen") || k.Contains("Bearbeiten")), Is.False);
    }

    /// Wirkung statt Anwesenheit (Lehre der Modulpruefung Dateien, hier nachgezogen): Der
    /// Knopf war nur darauf geprueft, DASS es ihn gibt - eine Umverdrahtung auf ein
    /// falsches Ziel waere gruen geblieben.
    [Test]
    public void Zur_Liste_fuehrt_auf_die_Nachrichtenliste()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.GESENDET)]));

        var cut = Seite(handler, takt: 100_000);
        cut.WaitForState(() => cut.FindAll("li.fs-zustellzeile").Count == 1);

        var zurueck = cut.FindAll("a.mud-button-root").Single(a => a.TextContent.Trim() == "Zur Liste");
        Assert.That(zurueck.GetAttribute("href"), Is.EqualTo("/nachrichten"));
    }

    [Test]
    public void Beim_Verlassen_der_Seite_endet_der_Takt()
    {
        var handler = new ApiHandler();
        handler.Fassungen.Enqueue(Nachricht([Z(1, 41, ZustellStatus.OFFEN)]));

        Seite(handler, takt: 10);
        WarteBis(() => Abfragen(handler) >= 2, "der Takt hat mindestens einmal nachgefragt");

        // bUnit 2.x: `DisposeComponents` sitzt am Renderer, nicht am Kontext.
        Renderer.DisposeComponents();
        var beimVerlassen = Abfragen(handler);
        Thread.Sleep(300);

        // Ohne `Dispose` liefe der Takt weiter und `InvokeAsync` auf einen verworfenen
        // Renderer wuerde werfen - der Test faengt beides.
        Assert.That(Abfragen(handler), Is.EqualTo(beimVerlassen));
    }
}
