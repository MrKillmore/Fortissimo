using Fortissimo.Web.Tests.Bausteine;
using System.Net;
using System.Net.Http.Json;
using Fortissimo.Shared.Auth;
using Fortissimo.Shared.Json;
using Fortissimo.Web.Auth;

namespace Fortissimo.Web.Tests.Auth;

/// Die einzige sicherheitsrelevante Nebenlaeufigkeitszusicherung der Aufgabe: bei
/// mehreren gleichzeitig abgelehnten Anfragen darf trotzdem nur eine echte
/// POST auth/refresh hinausgehen (sonst setzt jedes ueberzaehlige Refresh serverseitig ein
/// neues Erneuerungstoken und die anderen laufen ins Leere). AuthHandlerTests deckt das
/// nicht ab - dort steht die Attrappe ErneuerungFake fuer ITokenErneuerung, die kein
/// eigenes Semaphore hat und nur zaehlt, wie oft sie gerufen wurde.
///
/// Die Tests hier orchestrieren die Ueberschneidung deterministisch ueber eine
/// TaskCompletionSource statt ueber Task.Delay/Thread.Sleep: Ein async-Aufruf laeuft in
/// C# synchron bis zur ersten echten Unterbrechung (einem noch nicht abgeschlossenen
/// Await). Solange Speicher-Attrappe und Semaphore sofort verfuegbar sind, ist das genau
/// der Zeitpunkt des HTTP-Aufrufs - der erste Erneuere()-Aufruf haelt das Tor also schon,
/// wenn der zweite und dritte gestartet werden, ganz ohne Zeitsteuerung.
public class TokenErneuerungTests
{
    /// Beantwortet den ersten Aufruf erst, wenn ErsteAntwort.SetResult faellt; jeder
    /// weitere Aufruf (den es laut Entwurf gar nicht geben duerfte) bekaeme sofort eine
    /// zweite Antwort - so faellt ein Bruch der Zusicherung am Zaehler auf, statt den Test
    /// haengen zu lassen.
    private sealed class GesteuertesDrehbuch : HttpMessageHandler
    {
        private int aufrufe;
        public int Aufrufe => aufrufe;
        public TaskCompletionSource<HttpResponseMessage> ErsteAntwort { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct) =>
            Interlocked.Increment(ref aufrufe) == 1
                ? ErsteAntwort.Task
                : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }

    private sealed class FabrikFake(HttpMessageHandler innen) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(innen, disposeHandler: false) { BaseAddress = new Uri("http://test.local/api/") };
    }

    private static HttpResponseMessage Antwort(HttpStatusCode status, string? neuesToken = null)
    {
        var nachricht = new HttpResponseMessage(status);
        if (neuesToken is not null)
            nachricht.Content = JsonContent.Create(new AccessTokenAntwort(neuesToken), options: JsonVertrag.Optionen);
        return nachricht;
    }

    private static async Task<TokenSpeicher> Speicher()
    {
        var s = new TokenSpeicher(new BrowserSpeicherFake());
        await s.SetzeBeide(new TokenPaar("alt", "erneuerung-token"));
        return s;
    }

    [Test]
    public async Task Loest_bei_mehreren_gleichzeitigen_Aufrufen_nur_eine_echte_Erneuerung_aus()
    {
        var drehbuch = new GesteuertesDrehbuch();
        var speicher = await Speicher();
        var erneuerung = new TokenErneuerung(new FabrikFake(drehbuch), speicher);

        // Synchron gestartet, nicht ueber Task.Run: der erste Aufruf laeuft bis zum
        // echten HTTP-Aufruf durch (Speicher- und Semaphore-Zugriffe schliessen bei einem
        // freien Tor sofort ab) und haelt dort inne, weil ErsteAntwort noch offen ist -
        // erst dann starten der zweite und dritte Aufruf und stellen sich hinter das Tor.
        var erster = erneuerung.Erneuere();
        var zweiter = erneuerung.Erneuere();
        var dritter = erneuerung.Erneuere();

        drehbuch.ErsteAntwort.SetResult(Antwort(HttpStatusCode.OK, "neu"));
        var ergebnisse = await Task.WhenAll(erster, zweiter, dritter);

        Assert.That(drehbuch.Aufrufe, Is.EqualTo(1), "Es duerfte nur eine echte Erneuerungsanfrage hinausgehen.");
        Assert.That(ergebnisse, Is.All.True);
        Assert.That(speicher.Zugang, Is.EqualTo("neu"), "Alle Aufrufer muessen dasselbe neue Token sehen.");
    }

    /// Scheitert die eine echte Anfrage, muessen alle Wartenden false sehen - keiner darf
    /// es noch einmal selbst versuchen.
    [Test]
    public async Task Meldet_bei_gescheiterter_Erneuerung_allen_Aufrufern_fehlschlag_und_sendet_trotzdem_nur_einmal()
    {
        var drehbuch = new GesteuertesDrehbuch();
        var speicher = await Speicher();
        var erneuerung = new TokenErneuerung(new FabrikFake(drehbuch), speicher);

        var erster = erneuerung.Erneuere();
        var zweiter = erneuerung.Erneuere();

        drehbuch.ErsteAntwort.SetResult(Antwort(HttpStatusCode.Unauthorized));
        var ergebnisse = await Task.WhenAll(erster, zweiter);

        Assert.That(drehbuch.Aufrufe, Is.EqualTo(1));
        Assert.That(ergebnisse, Is.All.False);
        Assert.That(speicher.Zugang, Is.Null, "Eine gescheiterte Erneuerung muss das Zugangstoken leeren.");
    }
}
