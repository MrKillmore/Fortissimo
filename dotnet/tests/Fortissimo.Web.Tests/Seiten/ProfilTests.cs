using Fortissimo.Web.Tests.Bausteine;
using System.Net;
using System.Text;
using Bunit;
using Fortissimo.Shared.Mein;
using Fortissimo.Shared.Push;
using Fortissimo.Web.Auth;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Tests.Auth;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace Fortissimo.Web.Tests.Seiten;

/// Die ersten beiden Pruefungen sind der Grund fuer diese Aufgabe. Sie brauchen den
/// tatsaechlich abgeschickten JSON-Rumpf, nicht das DTO - deshalb ein Handler, der
/// mitschreibt.
///
/// `[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]`, nicht im Auftragstext, aber ohne
/// das teilen sich alle Testmethoden dieser Klasse eine einzige BunitContext-Instanz (NUnit-
/// Standard) - das erste Rendern sperrt deren Services-Provider fuer weitere
/// Registrierungen, und jeder zweite Aufruf von Seite(...) scheitert dann an
/// `Services.AddSingleton(...)` mit einer InvalidOperationException. Reproduziert, siehe
/// Bericht. Wortgleiches Attribut wie NachrichtNeuTests/MitgliedLayoutTests.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ProfilTests : BunitContext
{
    private sealed class Mitschrift(MeinProfilDto profil) : HttpMessageHandler
    {
        public List<string> Ruempfe { get; } = [];

        /// Aufgabe 8: `PushEinstellung` (jetzt Teil jeder gerenderten Profilseite, siehe
        /// Profil.razor) fragt beim Laden zusaetzlich `GET push/schluessel` ab - eine
        /// URL-unabhaengige Antwort (wie zuvor) wuerde dort in `PushSchluesselAntwort(null,
        /// false)` verwandelt (fehlende Felder werden bei Werttypen stillschweigend zu
        /// ihrem Standardwert, kein Fehler) und den Abschnitt immer als "nicht
        /// eingerichtet" zeigen - fuer
        /// Bietet_die_E_Mail_Wahl_nur_bei_angemeldetem_Geraet_an waere das falsch (dort muss
        /// der Abschnitt bis zur E-Mail-Wahl durchkommen). Deshalb hier extra beantwortet.
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            if (a.Content is not null) Ruempfe.Add(await a.Content.ReadAsStringAsync(ct));

            if (a.RequestUri!.AbsolutePath.EndsWith("push/schluessel"))
            {
                var pushJson = System.Text.Json.JsonSerializer.Serialize(
                    new PushSchluesselAntwort("test-vapid-schluessel", true), Fortissimo.Shared.Json.JsonVertrag.Optionen);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(pushJson, Encoding.UTF8, "application/json"),
                };
            }

            var json = System.Text.Json.JsonSerializer.Serialize(profil, Fortissimo.Shared.Json.JsonVertrag.Optionen);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        }
    }

    private static MeinProfilDto Profil(string? strasse = "Hauptstr. 1", string? telefon = "0421 1234",
        bool hatPushAbo = true) =>
        new(1, "M-7", "Lina", "Ahrens", strasse, "28195", "Bremen", telefon, "lina@verein.de",
            "aktiv", new DateTime(2019, 3, 1, 0, 0, 0, DateTimeKind.Utc), "Flöte", "Dienstags",
            [], [], [], BenachrichtigungPerEmail: true, HatPushAbo: hatPushAbo);

    /// Der Kern von Feld<T>: Ein geleertes Feld muss als ausdrueckliches null hinausgehen,
    /// sonst bleibt die alte Strasse stehen und der Benutzer sieht ein erfolgreiches
    /// Speichern ohne Wirkung.
    [Test]
    public async Task Leeren_eines_Feldes_sendet_ein_ausdrueckliches_null()
    {
        var mitschrift = new Mitschrift(Profil());
        var seite = Kontaktdatenseite(mitschrift);

        seite.Find("input[name=strasse]").Change("");
        await seite.Find("form.fs-kontakt").SubmitAsync();

        Assert.That(mitschrift.Ruempfe, Has.Count.EqualTo(1));
        Assert.That(mitschrift.Ruempfe[0], Does.Contain("\"strasse\":null"));
    }

    /// Die Kehrseite: Ein Feld, das der Benutzer gar nicht angefasst hat, darf nicht im
    /// Rumpf stehen. Sonst loescht das Speichern der Anschrift die Telefonnummer.
    [Test]
    public async Task Ein_nicht_angefasstes_Feld_steht_nicht_im_Rumpf()
    {
        var mitschrift = new Mitschrift(Profil());
        var seite = Kontaktdatenseite(mitschrift);

        seite.Find("input[name=strasse]").Change("Domshof 2");
        await seite.Find("form.fs-kontakt").SubmitAsync();

        Assert.That(mitschrift.Ruempfe[0], Does.Contain("\"strasse\":\"Domshof 2\""));
        Assert.That(mitschrift.Ruempfe[0], Does.Not.Contain("telefon"));
    }

    /// Ohne angemeldetes Geraet darf E-Mail nicht abwaehlbar sein - sonst kaeme gar nichts
    /// mehr an (siehe MeinProfilDto.HatPushAbo).
    [Test]
    public void Bietet_die_E_Mail_Wahl_nur_bei_angemeldetem_Geraet_an()
    {
        Assert.That(Seite(new Mitschrift(Profil(hatPushAbo: false))).FindAll("input[name=perEmail]"), Is.Empty);
        Assert.That(Seite(new Mitschrift(Profil(hatPushAbo: true))).FindAll("input[name=perEmail]"), Has.Count.EqualTo(1));
    }

    /// Leere Listen bekommen einen Satz, keine leere Flaeche.
    [TestCase("Dir ist aktuell kein Instrument zugeordnet.")]
    [TestCase("Dir ist aktuell keine Vereinsausrüstung zugeordnet.")]
    public void Sagt_bei_leeren_Abschnitten_was_los_ist(string erwartet) =>
        Assert.That(Seite(new Mitschrift(Profil())).Markup, Does.Contain(erwartet));

    /// Ohne Erfolg genug fuer diesen Test - Abmelden() ruft `Zustand.Abmelden()` direkt,
    /// nie den Erneuerungspfad.
    private sealed class ErneuerungFake : Fortissimo.Web.Auth.ITokenErneuerung
    {
        public Task<bool> Erneuere() => Task.FromResult(false);
    }

    /// Korrekturrunde 1 zu Aufgabe 8: Der Mitgliederbereich hatte ueberhaupt keinen
    /// Abmelden-Weg. Dieser Test rendert `Profil` direkt (kein `MudDialogProvider` noetig,
    /// keine Dialoge im Spiel) mit einem echten `TokenSpeicher`/`FortissimoAuthStateProvider`
    /// statt der uebrigen Tests' Wegwerf-Registrierung (siehe `Seite(...)`, die diese beiden
    /// Dienste nur fuer die [Inject]-Aufloesung braucht, nie fuer eine Pruefung) - nur so
    /// laesst sich beobachten, ob der Knopf tatsaechlich beide Token leert und zur
    /// Anmeldeseite navigiert, nicht nur, dass er sich klicken laesst.
    [Test]
    public async Task Abmelden_leert_beide_Token_und_navigiert_zur_Anmeldeseite()
    {
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        var mitschrift = new Mitschrift(Profil());
        var client = new HttpClient(mitschrift) { BaseAddress = new Uri("http://test.local/api/") };
        Services.AddSingleton(new Fortissimo.Web.Api.Api(client));
        Services.AddScoped<Rueckmeldung>();
        Services.AddScoped<Push>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        var pushModul = JSInterop.SetupModule("./push.js");
        pushModul.Setup<bool>("unterstuetzt").SetResult(true);
        pushModul.Setup<bool>("istApple").SetResult(false);
        pushModul.Setup<PushAboDto?>("bestehendesAbo").SetResult(null);

        var speicherFake = new BrowserSpeicherFake();
        await speicherFake.Schreibe(TokenSpeicher.SchluesselErneuerung, "test-erneuerungstoken");
        var tokenSpeicher = new TokenSpeicher(speicherFake);
        tokenSpeicher.SetzeZugang("test-zugangstoken");
        Services.AddSingleton(tokenSpeicher);
        Services.AddSingleton(new FortissimoAuthStateProvider(tokenSpeicher, new ErneuerungFake()));

        var cut = Render<global::Fortissimo.Web.Seiten.Mein.Profil>();
        var knopf = cut.FindAll("button").Single(b => b.TextContent.Trim() == "Abmelden");
        await knopf.ClickAsync(new());

        Assert.That(tokenSpeicher.Zugang, Is.Null, "Zugangstoken haette geleert sein muessen");
        Assert.That(await speicherFake.Lese(TokenSpeicher.SchluesselErneuerung), Is.Null,
            "Erneuerungstoken haette aus dem Browserspeicher entfernt sein muessen");
        Assert.That(Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("/anmelden"));
    }

    /// Korrekturrunde 2: Vor der Erweiterung von FormularDialog hatte das eigene
    /// `&lt;EditForm&gt;` in KontaktdatenDialog ein Submit-Ereignis, das unabhaengig vom
    /// Knopf-Sperrzustand `sendet` lief - ein zweites Absenden per Eingabetaste waehrend
    /// eines laufenden Speicherns loeste `Api.UpdateProfil` ein zweites Mal aus. Dieser
    /// Test haelt die erste Antwort absichtlich zurueck (`VerzoegerteMitschrift`), damit das
    /// zweite `SubmitAsync()` garantiert waehrend des laufenden ersten Aufrufs ankommt -
    /// ohne diese Verzoegerung waere ein bereits abgeschlossener erster Aufruf kein Test
    /// mehr fuer die Sperre. Mit der alten Fassung von FormularDialog wurde
    /// `PatchAufrufe == 2`; mit der Sperre bleibt es bei genau einem Aufruf.
    [Test]
    public async Task Sperrt_doppelte_Ausloesung_ueber_den_Enter_Pfad()
    {
        var mitschrift = new VerzoegerteMitschrift(Profil());
        var seite = Kontaktdatenseite(mitschrift);

        var formular = seite.Find("form.fs-kontakt");

        var erste = formular.SubmitAsync();
        var zweite = formular.SubmitAsync();
        mitschrift.Freigeben();
        await Task.WhenAll(erste, zweite);

        Assert.That(mitschrift.PatchAufrufe, Is.EqualTo(1));
    }

    // **Dieser Test ist am 2026-09-15 entfallen.** Er pruefte, dass ein fehlgeschlagenes
    // NACHLADEN nach dem Speichern gemeldet wird - `LadeLeise()` im Profil, ausgeloest vom
    // schliessenden Dialog. Seit die Kontaktdaten eine eigene Seite sind, gibt es dieses
    // Nachladen nicht mehr: Nach dem Speichern wird auf das Profil zurueckgesprungen, und
    // das laedt beim Aufbau ohnehin - ein Fehler dabei landet in seinem eigenen
    // `Ladezustand`, der seit jeher geprueft ist.

    /// PATCH gelingt immer; das zweite GET (das erste laedt die Seite beim ersten Rendern,
    /// das zweite ist das Nachladen aus LadeLeise() nach dem Speichern) antwortet mit 500.
    private sealed class ScheiterndesNachladenMitschrift(MeinProfilDto profil) : HttpMessageHandler
    {
        private int getAufrufe;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            if (a.Method == HttpMethod.Get && ++getAufrufe > 1)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));

            var json = System.Text.Json.JsonSerializer.Serialize(profil, Fortissimo.Shared.Json.JsonVertrag.Optionen);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
        }
    }

    /// Wie Mitschrift, haelt aber jede PATCH-Antwort zurueck, bis der Test sie per
    /// Freigeben() freigibt - so laesst sich zuverlaessig ein zweiter Aufruf waehrend des
    /// laufenden ersten simulieren, ohne auf Zufallstiming angewiesen zu sein.
    private sealed class VerzoegerteMitschrift(MeinProfilDto profil) : HttpMessageHandler
    {
        private readonly TaskCompletionSource tor = new();

        public int PatchAufrufe { get; private set; }

        public void Freigeben() => tor.SetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            if (a.Method == HttpMethod.Patch)
            {
                PatchAufrufe++;
                await tor.Task;
            }

            var json = System.Text.Json.JsonSerializer.Serialize(profil, Fortissimo.Shared.Json.JsonVertrag.Optionen);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        }
    }

    /// Baut die Seite mit dem mitschreibenden Handler dahinter. Die Hilfsmethode steht
    /// hier ausgeschrieben, weil ihr Aufbau (Api ueber HttpClient, Rueckmeldung, Dialoge)
    /// in jeder Seiten-Testklasse gebraucht wird.
    ///
    /// Rueckgabetyp `IRenderedComponent&lt;ContainerFragment&gt;`, nicht
    /// `IRenderedComponent&lt;Profil&gt;`: Ein MudDialog rendert nicht in den Baum der
    /// Seite, die ihn oeffnet, sondern in den eigenen Baum von `MudDialogProvider`
    /// (empirisch bestaetigt - siehe Bericht, "Verifikation im Browser"/TDD-Nachweis:
    /// `seite.Find("input[name=strasse]")` findet nichts, solange `Profil` allein gerendert
    /// wird, obwohl derselbe Aufruf gegen den `MudDialogProvider` sofort den kompletten
    /// Dialoginhalt liefert). Ein zweiter, seiteneigener `<MudDialogProvider />` in
    /// `Profil.razor` waere keine Loesung, sondern ein neuer Fehler: Er liefe parallel zum
    /// globalen aus `App.razor` und liesse jeden Dialog doppelt erscheinen. Deshalb
    /// rendert dieser Test-Helfer beide - Provider und Seite - als gemeinsamen Baum ueber
    /// `BunitContext.Render(RenderFragment)`; dessen `ContainerFragment`-Ergebnistyp traegt
    /// `Find`/`FindAll`/`Markup` bereits selbst (`IRenderedComponent&lt;T&gt;` ist nur eine
    /// typisierte Verfeinerung davon fuer den Zugriff auf `.Instance`), keine der vier
    /// Pruefungen oben braucht mehr.
    ///
    /// Eigener, lokaler `BunitContext` je Aufruf statt der von `ProfilTests : BunitContext`
    /// geerbten Instanz: `Bietet_die_E_Mail_Wahl_nur_bei_angemeldetem_Geraet_an` ruft
    /// `Seite(...)` zweimal in einer Testmethode auf. Auf der geerbten, geteilten Instanz
    /// sperrt das erste `Render(...)` deren `BunitServiceProvider` fuer weitere
    /// Registrierungen (siehe `BunitServiceProvider.CheckInitializedAndThrow`) - der
    /// zweite Aufruf scheitert dann an `Services.AddSingleton(...)`. Reproduziert, siehe
    /// Bericht.
    ///
    /// `global::Fortissimo.Web.Seiten.Mein.Profil`, nicht nur `Seiten.Mein.Profil`: Diese
    /// Klasse liegt selbst im Namensraum `Fortissimo.Web.Tests.Seiten` - dessen letztes
    /// Segment "Seiten" gewinnt bei einer unqualifizierten Suche nach "Seiten" immer gegen
    /// den gleichnamigen Namensraum `Fortissimo.Web.Seiten` (CS0234, unabhaengig von jedem
    /// `using`). Zusaetzlich traegt diese Klasse selbst eine Methode `Profil(...)` (die
    /// Testdaten-Fabrik oben) - ein `using Fortissimo.Web.Seiten.Mein;` mit bloßem `Profil`
    /// waere also ein zweiter Konflikt (CS0118, wortgleich zur Begruendung bei `Api.Api`).
    /// `global::` umgeht beides.
    private static IRenderedComponent<Bunit.Rendering.ContainerFragment> Seite(HttpMessageHandler handler)
    {
        var kontext = new BunitContext();
        kontext.Services.AddMudServices();
        kontext.Services.AddScoped<Ladeanzeige>();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://test.local/api/") };
        kontext.Services.AddSingleton(new Fortissimo.Web.Api.Api(client));
        // Korrekturrunde 1: Profil/KontaktdatenDialog injizieren jetzt Rueckmeldung (Erfolgs-
        // Snackbar wie bei jedem anderen Speichervorgang im Projekt) - ohne Registrierung
        // wirft [Inject] beim Rendern, wortgleiches Muster wie NachrichtNeuTests.Setup() bzw.
        // TermineTests.
        kontext.Services.AddScoped<Rueckmeldung>();
        // Aufgabe 8: Profil rendert jetzt immer auch PushEinstellung im Abschnitt
        // "Benachrichtigungen" - ohne diese Registrierung wirft [Inject] beim Rendern
        // (wortgleiches Muster wie bei Rueckmeldung direkt darueber).
        kontext.Services.AddScoped<Push>();
        // Korrekturrunde 1 zu Aufgabe 8: Profil injiziert jetzt auch Zustand (fuer den neuen
        // Abmelden-Knopf) - hier nur eine Wegwerf-Registrierung fuer die [Inject]-Aufloesung,
        // keiner der Tests unten prueft das Abmelden selbst (das leistet
        // Abmelden_leert_beide_Token_und_navigiert_zur_Anmeldeseite weiter unten, mit einer
        // eigenen, echten Instanz statt dieser hier).
        var wegwerfSpeicher = new TokenSpeicher(new BrowserSpeicherFake());
        kontext.Services.AddSingleton(wegwerfSpeicher);
        kontext.Services.AddSingleton(new FortissimoAuthStateProvider(wegwerfSpeicher, new ErneuerungFake()));
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;
        // Das Push-Modul wird ueber diese Pruefungen hinweg fest auf "unterstuetzter
        // Desktop-Browser mit bereits angemeldetem Geraet" gestellt - keine der Pruefungen
        // hier will den eigenen Zustandsautomaten von PushEinstellung pruefen (das leistet
        // PushEinstellungTests), sondern nur ein deterministisches Umfeld dafuer, dass
        // Bietet_die_E_Mail_Wahl_nur_bei_angemeldetem_Geraet_an ueberhaupt bis zur
        // E-Mail-Wahl durchkommt. Ohne dieses Setup laege der JS-Modulimport (Loose-Modus)
        // bei `default(IJSObjectReference)` (null), jeder Aufruf darauf schluege fehl, und
        // der Abschnitt bliebe immer bei "Dieser Browser kann keine Meldungen empfangen." -
        // die E-Mail-Wahl waere dann nie erreichbar, unabhaengig von HatPushAbo.
        var pushModul = kontext.JSInterop.SetupModule("./push.js");
        pushModul.Setup<bool>("unterstuetzt").SetResult(true);
        pushModul.Setup<bool>("istApple").SetResult(false);
        pushModul.Setup<bool>("alsAppInstalliert").SetResult(false);
        pushModul.Setup<PushAboDto?>("bestehendesAbo")
            .SetResult(new PushAboDto { Endpoint = "https://push.example/ep", P256dh = "p", Auth = "a" });
        // Seit v3.1.12 genuegt ein vorhandenes Abo nicht mehr - es muss auch zum
        // VAPID-Schluessel des Servers gehoeren. Ohne diese Antwort lieferte der
        // Loose-Modus `false`, das Abo galte als veraltet, und die E-Mail-Wahl waere
        // wieder unerreichbar. Mit dem Schluessel als Argument, weil bUnit den Aufruf sonst
        // nicht zuordnet - er kommt aus der Antwort auf `push/schluessel` oben.
        pushModul.Setup<bool>("aboPasstZumSchluessel", "test-vapid-schluessel").SetResult(true);
        return kontext.Render(builder =>
        {
            builder.OpenComponent<MudDialogProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<global::Fortissimo.Web.Seiten.Mein.Profil>(1);
            builder.CloseComponent();
        });
    }

    /// **Die Kontaktdaten sind seit dem 2026-09-15 eine eigene Seite**, kein Dialog ueber
    /// dem Profil (Vorgabe: alle Formulare sind Einzelseiten). Die vier Tests, die frueher
    /// den Dialog ueber `button.fs-kontakt-aendern` oeffneten, rendern sie jetzt direkt -
    /// derselbe Aufbau wie `Seite(...)`, nur eine andere Wurzelkomponente.
    private static IRenderedComponent<Bunit.Rendering.ContainerFragment> Kontaktdatenseite(HttpMessageHandler handler)
    {
        var kontext = new BunitContext();
        kontext.Services.AddMudServices();
        kontext.Services.AddScoped<Ladeanzeige>();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://test.local/api/") };
        kontext.Services.AddSingleton(new Fortissimo.Web.Api.Api(client));
        kontext.Services.AddScoped<Rueckmeldung>();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;
        var seite = kontext.Render(builder =>
        {
            builder.OpenComponent<MudDialogProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<global::Fortissimo.Web.Seiten.Mein.Kontaktdaten>(1);
            builder.CloseComponent();
        });
        seite.WaitForState(() => seite.FindAll("form.fs-kontakt").Count == 1);
        return seite;
    }
}
