using System.Net;
using System.Text;
using Bunit;
using Fortissimo.Shared.Push;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using MudBlazor.Services;

namespace Fortissimo.Web.Tests.Bausteine;

/// Die vier Zustaende aus dem Auftragstext, in derselben Reihenfolge geprueft wie in
/// PushEinstellung.razor. Push selbst (echte Browser-Erlaubnis, echter Service Worker)
/// laesst sich nicht sinnvoll in bUnit pruefen - dafuer gibt es Schritt 4 im Bericht (von
/// Hand am laufenden Stack). Hier geht es um die Zustandslogik der Oberflaeche: Welcher
/// der vier Texte/Knoepfe erscheint bei welcher Kombination aus Server-, Browser- und
/// Geraetezustand, und loesen die Knoepfe die richtigen Aufrufe aus.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class PushEinstellungTests : BunitContext
{
    /// Zeichnet jeden Aufruf (Pfad, Rumpf) auf und beantwortet `push/schluessel` mit dem
    /// uebergebenen Zustand - alles andere (die beiden POST-Endpunkte) mit 204, wie die
    /// echte API es tut (siehe PushController).
    private sealed class PushHandler(bool aktiv = true, string? schluessel = "vapid-schluessel") : HttpMessageHandler
    {
        public List<(string Pfad, string? Rumpf)> Aufrufe { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            var rumpf = a.Content is null ? null : await a.Content.ReadAsStringAsync(ct);
            Aufrufe.Add((a.RequestUri!.AbsolutePath, rumpf));

            if (a.RequestUri!.AbsolutePath.EndsWith("push/schluessel"))
            {
                var json = System.Text.Json.JsonSerializer.Serialize(
                    new PushSchluesselAntwort(schluessel, aktiv), Fortissimo.Shared.Json.JsonVertrag.Optionen);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json"),
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }
    }

    private static readonly PushAboDto Abo = new() { Endpoint = "https://push.example/ep", P256dh = "p", Auth = "a" };

    private PushHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<PushEinstellung> Rendern(bool hatPushAbo = false, bool perEmail = false, EventCallback<bool> perEmailGeaendert = default)
    {
        Services.AddSingleton(new Fortissimo.Web.Api.Api(new HttpClient(handler) { BaseAddress = new Uri("http://test.local/api/") }));
        Services.AddScoped<Push>();
        Services.AddScoped<Rueckmeldung>();
        return Render<PushEinstellung>(p => p
            .Add(x => x.HatPushAbo, hatPushAbo)
            .Add(x => x.PerEmail, perEmail)
            .Add(x => x.PerEmailGeaendert, perEmailGeaendert));
    }

    /// Zustand 1: Der Server hat kein VAPID-Paar - keiner der drei folgenden Zustaende darf
    /// dann noch geprueft werden (deshalb hier absichtlich gar kein JS-Modul konfiguriert:
    /// wuerde die Reihenfolge in PushEinstellung.razor verletzt, riefe die Komponente
    /// trotzdem `unterstuetzt()` auf und die Loose-JSInterop wuerde das klaglos mit
    /// `default(bool)` beantworten - dieser Test faengt genau das ab, weil ohne jedes
    /// SetupModule ein tatsaechlicher Aufruf des Moduls eine Ausnahme waeufe (null-Referenz
    /// auf das nie importierte Modul), Ladehelfer sie schluckt und der Text dann FALSCH
    /// "nicht eingerichtet" zeigen wuerde statt whatever Zustand 2-4 - fuer Zustand 1 ist
    /// das zufaellig derselbe Text, das eigentliche Kriterium dieses Tests ist daher der
    /// fehlende Knopf, siehe unten.
    [Test]
    public void Server_ohne_VAPID_zeigt_Hinweis_ohne_jeden_Knopf()
    {
        handler = new PushHandler(aktiv: false, schluessel: null);
        var cut = Rendern();

        Assert.That(cut.Markup, Does.Contain("Push-Meldungen sind für diesen Verein nicht eingerichtet."));
        Assert.That(cut.FindAll("button"), Is.Empty);
    }

    [Test]
    public void Browser_ohne_Unterstuetzung_zeigt_eigenen_Hinweis()
    {
        handler = new PushHandler();
        JSInterop.SetupModule("./push.js").Setup<bool>("unterstuetzt").SetResult(false);

        var cut = Rendern();

        Assert.That(cut.Markup, Does.Contain("Dieser Browser kann keine Meldungen empfangen."));
        Assert.That(cut.FindAll("button"), Is.Empty);
    }

    [Test]
    public void Apple_Geraet_ohne_installierte_App_verweist_auf_den_Home_Bildschirm()
    {
        handler = new PushHandler();
        var modul = JSInterop.SetupModule("./push.js");
        modul.Setup<bool>("unterstuetzt").SetResult(true);
        modul.Setup<bool>("istApple").SetResult(true);
        modul.Setup<bool>("alsAppInstalliert").SetResult(false);

        var cut = Rendern();

        Assert.That(cut.Markup, Does.Contain("Zum Home-Bildschirm"));
        Assert.That(cut.FindAll("button"), Is.Empty);
    }

    /// Ein Apple-Geraet, das bereits als App installiert ist, bekommt den normalen
    /// Zustand 4 - der Hinweis aus Zustand 3 gilt nur "nicht installiert".
    [Test]
    public void Apple_Geraet_als_App_installiert_bekommt_den_normalen_Knopf()
    {
        handler = new PushHandler();
        var modul = JSInterop.SetupModule("./push.js");
        modul.Setup<bool>("unterstuetzt").SetResult(true);
        modul.Setup<bool>("istApple").SetResult(true);
        modul.Setup<bool>("alsAppInstalliert").SetResult(true);
        modul.Setup<PushAboDto?>("bestehendesAbo").SetResult(null);

        var cut = Rendern();

        Assert.That(cut.Markup, Does.Not.Contain("Zum Home-Bildschirm"));
        Assert.That(cut.Find("button").TextContent, Does.Contain("einschalten"));
    }

    [Test]
    public void Ohne_bestehendes_Abo_zeigt_den_Einschalten_Knopf_und_keine_E_Mail_Wahl()
    {
        handler = new PushHandler();
        var modul = JSInterop.SetupModule("./push.js");
        modul.Setup<bool>("unterstuetzt").SetResult(true);
        modul.Setup<bool>("istApple").SetResult(false);
        modul.Setup<PushAboDto?>("bestehendesAbo").SetResult(null);

        // HatPushAbo=true, aber dieses Geraet selbst hat kein Abo - die E-Mail-Wahl darf
        // trotzdem nicht erscheinen (siehe Kommentar in PushEinstellung.razor).
        var cut = Rendern(hatPushAbo: true);

        Assert.That(cut.Find("button").TextContent, Does.Contain("Meldungen auf diesem Gerät einschalten"));
        Assert.That(cut.FindAll("input[name=perEmail]"), Is.Empty);
    }

    [Test]
    public void Mit_bestehendem_Abo_zeigt_den_Abschalten_Knopf()
    {
        handler = new PushHandler();
        var modul = JSInterop.SetupModule("./push.js");
        modul.Setup<bool>("unterstuetzt").SetResult(true);
        modul.Setup<bool>("istApple").SetResult(false);
        modul.Setup<PushAboDto?>("bestehendesAbo").SetResult(Abo);
        modul.Setup<bool>("aboPasstZumSchluessel", "vapid-schluessel").SetResult(true);

        var cut = Rendern();

        Assert.That(cut.Find("button").TextContent, Does.Contain("Meldungen auf diesem Gerät abschalten"));
    }

    /// Die eigentliche Doppelbedingung fuer die E-Mail-Wahl: angemeldetes Geraet UND
    /// `HatPushAbo` (aus dem Profil durchgereicht) - beide muessen zutreffen.
    [TestCase(true, true, true)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, false)]
    public void Bietet_die_E_Mail_Wahl_nur_bei_angemeldetem_Geraet_und_HatPushAbo(
        bool geraetAngemeldet, bool hatPushAbo, bool erwartetSichtbar)
    {
        handler = new PushHandler();
        var modul = JSInterop.SetupModule("./push.js");
        modul.Setup<bool>("unterstuetzt").SetResult(true);
        modul.Setup<bool>("istApple").SetResult(false);
        modul.Setup<PushAboDto?>("bestehendesAbo").SetResult(geraetAngemeldet ? Abo : null);
        modul.Setup<bool>("aboPasstZumSchluessel", "vapid-schluessel").SetResult(true);

        var cut = Rendern(hatPushAbo: hatPushAbo, perEmail: true);

        Assert.That(cut.FindAll("input[name=perEmail]"), erwartetSichtbar ? Has.Count.EqualTo(1) : Is.Empty);
    }

    [Test]
    public async Task Anmelden_ruft_Abonniere_und_die_API_auf_und_wechselt_den_Knopf()
    {
        handler = new PushHandler();
        var modul = JSInterop.SetupModule("./push.js");
        modul.Setup<bool>("unterstuetzt").SetResult(true);
        modul.Setup<bool>("istApple").SetResult(false);
        modul.Setup<PushAboDto?>("bestehendesAbo").SetResult(null);
        modul.Setup<PushAboDto>("abonniere", "vapid-schluessel").SetResult(Abo);

        var cut = Rendern();
        await cut.Find("button").ClickAsync(new());

        Assert.That(cut.Find("button").TextContent, Does.Contain("abschalten"));
        Assert.That(handler.Aufrufe, Has.Some.Matches<(string Pfad, string? Rumpf)>(
            a => a.Pfad.EndsWith("push/abo") && a.Rumpf!.Contains(Abo.Endpoint)));
    }

    [Test]
    public async Task Abmelden_ruft_die_API_und_Kuendige_auf_und_wechselt_den_Knopf()
    {
        handler = new PushHandler();
        var modul = JSInterop.SetupModule("./push.js");
        modul.Setup<bool>("unterstuetzt").SetResult(true);
        modul.Setup<bool>("istApple").SetResult(false);
        modul.Setup<PushAboDto?>("bestehendesAbo").SetResult(Abo);
        modul.Setup<bool>("aboPasstZumSchluessel", "vapid-schluessel").SetResult(true);
        modul.SetupVoid("kuendige").SetVoidResult();

        var cut = Rendern();
        await cut.Find("button").ClickAsync(new());

        Assert.That(cut.Find("button").TextContent, Does.Contain("einschalten"));
        Assert.That(handler.Aufrufe, Has.Some.Matches<(string Pfad, string? Rumpf)>(
            a => a.Pfad.EndsWith("push/abo/kuendigen") && a.Rumpf!.Contains(Abo.Endpoint)));
    }

    /// Eine abgelehnte Erlaubnis kommt als JSException aus push.js (siehe dessen
    /// `abonniere()`) - ihre Meldung muss unveraendert bei der Rueckmeldung ankommen,
    /// wortgleich zu PushEinstellung.tsx.anmelden. Ohne Rueckmeldung-Zugriff in bUnit
    /// (kein DOM-Element, ein Snackbar-Aufruf) prueft dieser Test den beobachtbaren Rest:
    /// Der Knopf bleibt auf "einschalten" stehen, weil `angemeldet` nie auf `true` wechselt.
    [Test]
    public async Task Abgelehnte_Erlaubnis_laesst_den_Knopf_auf_Einschalten_stehen()
    {
        handler = new PushHandler();
        var modul = JSInterop.SetupModule("./push.js");
        modul.Setup<bool>("unterstuetzt").SetResult(true);
        modul.Setup<bool>("istApple").SetResult(false);
        modul.Setup<PushAboDto?>("bestehendesAbo").SetResult(null);
        modul.Setup<PushAboDto>("abonniere", "vapid-schluessel")
            .SetException(new JSException("Ohne deine Erlaubnis kann der Verein keine Meldungen aufs Gerät schicken."));

        var cut = Rendern();
        await cut.Find("button").ClickAsync(new());

        Assert.That(cut.Find("button").TextContent, Does.Contain("einschalten"));
        Assert.That(handler.Aufrufe, Has.None.Matches<(string Pfad, string? Rumpf)>(a => a.Pfad.EndsWith("push/abo")));
    }

    // --- Zustand 5: Abo auf einem alten VAPID-Schluessel (v3.1.12) ---------------------
    //
    // Am 2026-09-16 musste das VAPID-Paar des Produktivservers neu erzeugt werden. Ein
    // damit unbrauchbar gewordenes Abo besteht im Browser unveraendert weiter - die
    // Oberflaeche zeigte deshalb ungeruehrt "Dieses Geraet bekommt Meldungen", waehrend in
    // Wahrheit nie wieder eine ankam.

    /// Der Kern: Ein Abo, das nicht zum Serverschluessel gehoert, darf nicht als
    /// angemeldet gelten - und der Abschnitt muss es aussprechen.
    ///
    /// SABOTAGE: In `PushEinstellung.razor.cs` `veraltet = true` durch `angemeldet = true`
    /// ersetzen - dann steht wieder die falsche Zusicherung da.
    [Test]
    public void Ein_Abo_auf_altem_Schluessel_gilt_nicht_als_angemeldet()
    {
        handler = new PushHandler();
        var modul = JSInterop.SetupModule("./push.js");
        modul.Setup<bool>("unterstuetzt").SetResult(true);
        modul.Setup<bool>("istApple").SetResult(false);
        modul.Setup<PushAboDto?>("bestehendesAbo").SetResult(Abo);
        modul.Setup<bool>("aboPasstZumSchluessel", "vapid-schluessel").SetResult(false);

        var cut = Rendern();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Markup, Does.Not.Contain("Dieses Gerät bekommt Meldungen."),
                "die Zusicherung waere unwahr - es kommt nichts an");
            Assert.That(cut.FindAll("[name=push-veraltet]"), Has.Count.EqualTo(1),
                "der Grund muss dastehen, nicht nur ein stilles Aus");
            Assert.That(cut.Find("[name=push-umschalten]").TextContent, Does.Contain("neu einschalten"));
        });
    }

    /// Die E-Mail-Wahl haengt an einem tatsaechlich empfangsbereiten Geraet. Bei einem
    /// veralteten Abo darf sie nicht erscheinen - sonst koennte jemand E-Mail abwaehlen und
    /// bekaeme gar nichts mehr.
    [Test]
    public void Bei_veraltetem_Abo_gibt_es_keine_E_Mail_Wahl()
    {
        handler = new PushHandler();
        var modul = JSInterop.SetupModule("./push.js");
        modul.Setup<bool>("unterstuetzt").SetResult(true);
        modul.Setup<bool>("istApple").SetResult(false);
        modul.Setup<PushAboDto?>("bestehendesAbo").SetResult(Abo);
        modul.Setup<bool>("aboPasstZumSchluessel", "vapid-schluessel").SetResult(false);

        var cut = Rendern(hatPushAbo: true, perEmail: true);

        Assert.That(cut.FindAll("input[name=perEmail]"), Is.Empty);
    }

    /// Beim Neueinschalten muss der TOTE Endpunkt beim Server gekuendigt werden. `abonniere`
    /// legt gleich darauf ein neues Abo mit neuem Endpunkt an - ohne das Kuendigen bliebe
    /// der alte als Karteileiche stehen und jeder Versand daran liefe ins Leere.
    [Test]
    public async Task Neu_einschalten_raeumt_den_toten_Endpunkt_beim_Server_ab()
    {
        handler = new PushHandler();
        var neuesAbo = new PushAboDto { Endpoint = "https://push.example/neu", P256dh = "p2", Auth = "a2" };
        var modul = JSInterop.SetupModule("./push.js");
        modul.Setup<bool>("unterstuetzt").SetResult(true);
        modul.Setup<bool>("istApple").SetResult(false);
        modul.Setup<PushAboDto?>("bestehendesAbo").SetResult(Abo);
        modul.Setup<bool>("aboPasstZumSchluessel", "vapid-schluessel").SetResult(false);
        modul.Setup<PushAboDto>("abonniere", "vapid-schluessel").SetResult(neuesAbo);

        var cut = Rendern();
        await cut.Find("[name=push-umschalten]").ClickAsync(new());

        Assert.Multiple(() =>
        {
            Assert.That(handler.Aufrufe, Has.Some.Matches<(string Pfad, string? Rumpf)>(
                a => a.Pfad.EndsWith("push/abo/kuendigen") && a.Rumpf!.Contains(Abo.Endpoint)),
                "der alte Endpunkt muss beim Server weg");
            Assert.That(handler.Aufrufe, Has.Some.Matches<(string Pfad, string? Rumpf)>(
                a => a.Pfad.EndsWith("push/abo") && a.Rumpf!.Contains(neuesAbo.Endpoint)),
                "das neue Abo muss angemeldet werden");
            Assert.That(cut.FindAll("[name=push-veraltet]"), Is.Empty, "der Hinweis ist danach weg");
            Assert.That(cut.Find("[name=push-umschalten]").TextContent, Does.Contain("abschalten"));
        });
    }

    /// Gegenprobe: Ein normales Einschalten OHNE veraltetes Abo darf nichts kuendigen.
    [Test]
    public async Task Normales_Einschalten_kuendigt_nichts()
    {
        handler = new PushHandler();
        var modul = JSInterop.SetupModule("./push.js");
        modul.Setup<bool>("unterstuetzt").SetResult(true);
        modul.Setup<bool>("istApple").SetResult(false);
        modul.Setup<PushAboDto?>("bestehendesAbo").SetResult(null);
        modul.Setup<PushAboDto>("abonniere", "vapid-schluessel").SetResult(Abo);

        var cut = Rendern();
        await cut.Find("[name=push-umschalten]").ClickAsync(new());

        Assert.That(handler.Aufrufe, Has.None.Matches<(string Pfad, string? Rumpf)>(
            a => a.Pfad.EndsWith("push/abo/kuendigen")));
    }

}
