using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.ZusageAntwort;
using Fortissimo.Web.Seiten.Oeffentlich;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Zu- und Absage ueber den Link aus der Erinnerungsmail - ohne Anmeldung, das Geheimnis
/// ist die UUID. Ueber die Frist entscheidet ausschliesslich der Server; die Seite zeigt
/// seine Auskunft und seine Meldungen.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ZusageTests : SeitenTestBasis
{
    private const string Uuid = "11111111-2222-3333-4444-555555555555";

    private sealed class ApiHandler : HttpMessageHandler
    {
        public ZusageAnsichtDto Ansicht { get; set; } = new(
            "Hanna Mustermann", "Frühlingsumzug", new DateTime(2026, 6, 14),
            "Marktplatz", "13:30", "Kirchplatz", "15:00",
            ZusageStatus.OFFEN, new DateTime(2026, 6, 7), true);

        public HttpStatusCode? GetFaellt { get; set; }
        public HttpStatusCode? PostFaellt { get; set; }

        /// Was tatsaechlich als Antwort beim Server ankam - der einzige Beleg dafuer, dass
        /// der Knopf "Absagen" nicht doch ZUGESAGT schickt.
        public List<ZusageStatus> Gesendet { get; } = [];

        public int Abrufe { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            // Pfad MIT der UUID: Eine Seite, die den Parameter der Route ignoriert und eine
            // feste oder leere UUID anfragt, muss hier auffliegen.
            if (!pfad.EndsWith($"zusage-antwort/{Uuid}", StringComparison.Ordinal))
                throw new InvalidOperationException($"unerwarteter Pfad: {pfad}");

            if (anfrage.Method == HttpMethod.Get)
            {
                Abrufe++;
                if (GetFaellt is { } getStand) return Fehler(getStand, "Dieser Link ist ungültig");
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(Ansicht, options: JsonVertrag.Optionen),
                };
            }

            if (anfrage.Method != HttpMethod.Post)
                throw new InvalidOperationException($"unerwartete Methode: {anfrage.Method}");

            using var rumpf = JsonDocument.Parse(await anfrage.Content!.ReadAsStringAsync(ct));
            var status = Enum.Parse<ZusageStatus>(rumpf.RootElement.GetProperty("status").GetString()!);
            Gesendet.Add(status);

            if (PostFaellt is { } postStand)
                return Fehler(postStand, "Die Frist für eine Rückmeldung ist abgelaufen");

            // Der naechste Abruf zeigt den neuen Stand - genau wie beim echten Server, und
            // damit prueft der Test zugleich, dass die Seite nach dem Senden neu laedt.
            Ansicht = Ansicht with { Status = status };
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        private static HttpResponseMessage Fehler(HttpStatusCode stand, string meldung) =>
            new(stand)
            {
                Content = new StringContent($"{{\"message\":\"{meldung}\"}}",
                    System.Text.Encoding.UTF8, "application/json"),
            };
    }

    /// Haelt die Antwort an, damit der Zwischenzustand beobachtbar wird.
    private sealed class AnhaltenderHandler : HttpMessageHandler
    {
        public ZusageAnsichtDto Ansicht { get; set; } = new(
            "Hanna Mustermann", "Frühlingsumzug", new DateTime(2026, 6, 14),
            null, null, null, null, ZusageStatus.OFFEN, new DateTime(2026, 6, 7), true);

        public TaskCompletionSource<HttpResponseMessage> Senden { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            // Pfad MIT der UUID, wie im ApiHandler daneben - und alles ausser GET und POST
            // fliegt auf, statt als "die Antwort wird gesendet" durchzugehen (Befund B-1 der
            // Pruefung zu Plan 5).
            var pfad = anfrage.RequestUri!.AbsolutePath;
            if (!pfad.EndsWith($"zusage-antwort/{Uuid}", StringComparison.Ordinal))
                throw new InvalidOperationException($"unerwarteter Pfad: {pfad}");

            if (anfrage.Method == HttpMethod.Get)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(Ansicht, options: JsonVertrag.Optionen),
                });

            if (anfrage.Method != HttpMethod.Post)
                throw new InvalidOperationException($"unerwartete Methode: {anfrage.Method}");

            return Senden.Task;
        }
    }

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<Zusage> Gerendert()
    {
        var cut = Render<Zusage>(p => p.Add(z => z.Uuid, Uuid));
        cut.WaitForState(() => !cut.Markup.Contains("Wird geladen"));
        return cut;
    }

    private static IElement Knopf(IRenderedComponent<Zusage> cut, string text) =>
        cut.FindAll("button").Single(b => b.TextContent.Contains(text));

    [Test]
    public void Zeigt_Termin_Frist_und_die_Person_um_die_es_geht()
    {
        var cut = Gerendert();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent, Is.EqualTo("Frühlingsumzug"));
            Assert.That(cut.Markup, Does.Contain("14.06.2026"));
            Assert.That(cut.Markup, Does.Contain("Hanna Mustermann"));
            Assert.That(cut.Markup, Does.Contain("Marktplatz, 13:30 Uhr"));
            Assert.That(cut.Markup, Does.Contain("Kirchplatz, 15:00 Uhr"));
            // Die Frist steht als rohes Kalenderdatum da, ohne Umrechnung nach Berlin -
            // sonst waere sie einen Tag zu frueh.
            Assert.That(cut.Markup, Does.Contain("07.06.2026"));
        });
        Assert.That(cut.Markup, Does.Not.Contain("Bisherige Antwort"), "Eine offene Zusage hat noch keine Antwort.");
    }

    [Test]
    public void Laesst_einen_Ort_ohne_Uhrzeit_ohne_Komma_stehen()
    {
        handler.Ansicht = handler.Ansicht with { TreffpunktUhrzeit = null, Auftrittsort = null };

        var cut = Gerendert();

        Assert.That(cut.Markup, Does.Contain("Marktplatz"));
        Assert.That(cut.Markup, Does.Not.Contain("Marktplatz,"));
        Assert.That(cut.Markup, Does.Not.Contain("Auftritt"));
    }

    [Test]
    public void Der_Knopf_Zusagen_schickt_ZUGESAGT_und_zeigt_den_gespeicherten_Stand()
    {
        var cut = Gerendert();

        Knopf(cut, "Zusagen").Click();

        cut.WaitForState(() => cut.Markup.Contains("Gespeichert"));
        Assert.That(handler.Gesendet, Is.EqualTo(new[] { ZusageStatus.ZUGESAGT }));
        Assert.That(cut.Markup, Does.Contain("Gespeichert: Zugesagt"));
        Assert.That(handler.Abrufe, Is.EqualTo(2), "Nach dem Senden muss der Stand neu geholt werden.");
    }

    /// Die Gegenprobe zum Test darueber: Waeren beide Knoepfe auf dieselbe Wirkung
    /// verdrahtet, bliebe einer der beiden Tests rot.
    [Test]
    public void Der_Knopf_Absagen_schickt_ABGESAGT()
    {
        var cut = Gerendert();

        Knopf(cut, "Absagen").Click();

        cut.WaitForState(() => cut.Markup.Contains("Gespeichert"));
        Assert.That(handler.Gesendet, Is.EqualTo(new[] { ZusageStatus.ABGESAGT }));
        Assert.That(cut.Markup, Does.Contain("Gespeichert: Abgesagt"));
    }

    [Test]
    public void Zeigt_eine_frueher_gegebene_Antwort_als_bisherige_an()
    {
        handler.Ansicht = handler.Ansicht with { Status = ZusageStatus.ABGESAGT };

        var cut = Gerendert();

        Assert.That(cut.Markup, Does.Contain("Bisherige Antwort: Abgesagt"));
        // role="status" am MudAlert, siehe Befund B-5.
        Assert.That(cut.Find("[role=status]").TextContent, Does.Contain("Bisherige Antwort: Abgesagt"));
        Assert.That(cut.FindAll("button").Select(b => b.TextContent.Trim()),
            Has.Some.Contains("Zusagen"), "Solange die Frist läuft, ist die Antwort änderbar.");
    }

    /// Die Frist entscheidet der Server (`AntwortMoeglich`), nicht die Oberflaeche.
    [Test]
    public void Bietet_nach_Fristende_keine_Knoepfe_mehr_an()
    {
        handler.Ansicht = handler.Ansicht with { AntwortMoeglich = false };

        var cut = Gerendert();

        Assert.That(cut.FindAll("button"), Is.Empty);
        Assert.That(cut.Find("[role=status]").TextContent,
            Does.Contain("Die Frist für eine Rückmeldung ist abgelaufen."));
        Assert.That(handler.Gesendet, Is.Empty);
    }

    [Test]
    public void Zeigt_bei_unbekanntem_Link_die_Meldung_des_Servers_und_keine_Knoepfe()
    {
        handler.GetFaellt = HttpStatusCode.NotFound;

        var cut = Gerendert();

        Assert.That(cut.Markup, Does.Contain("Dieser Link ist ungültig"));
        Assert.That(cut.FindAll("h1"), Is.Empty);
        Assert.That(cut.FindAll("button"), Is.Empty);
    }

    /// Ein gescheiterter Sendeversuch darf den geladenen Termin nicht vom Schirm nehmen -
    /// die Servermeldung steht NEBEN dem Inhalt.
    [Test]
    public void Laesst_den_Termin_stehen_wenn_der_Server_die_Antwort_ablehnt()
    {
        handler.PostFaellt = HttpStatusCode.Forbidden;
        var cut = Gerendert();

        Knopf(cut, "Zusagen").Click();

        cut.WaitForState(() => cut.Markup.Contains("Die Frist für eine Rückmeldung ist abgelaufen"));
        // Der abgelehnte Sendeversuch als role="alert" - er unterbricht (Befund B-5).
        Assert.That(cut.Find("[role=alert]").TextContent,
            Does.Contain("Die Frist für eine Rückmeldung ist abgelaufen"));
        Assert.That(cut.Find("h1").TextContent, Is.EqualTo("Frühlingsumzug"));
        Assert.That(cut.Markup, Does.Not.Contain("Gespeichert"));
    }

    [Test]
    public void Sperrt_beide_Knoepfe_waehrend_die_Antwort_unterwegs_ist()
    {
        var anhaltend = new AnhaltenderHandler();
        Services.AddSingleton(ApiMit(anhaltend));
        var cut = Gerendert();

        Knopf(cut, "Zusagen").Click();

        cut.WaitForState(() => cut.FindAll("button").All(b => b.HasAttribute("disabled")));
        // Der Zwischenstand wird angesagt, nicht nur gezeigt (Befund B-5).
        Assert.That(cut.FindAll("[role=status]").Select(e => e.TextContent),
            Has.Some.Contains("Antwort wird gesendet"));

        anhaltend.Ansicht = anhaltend.Ansicht with { Status = ZusageStatus.ZUGESAGT };
        anhaltend.Senden.SetResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        cut.WaitForState(() => cut.Markup.Contains("Gespeichert: Zugesagt"));
        Assert.That(cut.FindAll("button").Any(b => b.HasAttribute("disabled")), Is.False);
    }
}
