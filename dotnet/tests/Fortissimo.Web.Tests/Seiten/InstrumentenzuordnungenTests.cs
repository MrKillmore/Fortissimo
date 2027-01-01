using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Instrumentenzuordnungen;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class InstrumentenzuordnungenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<InstrumentenzuordnungDto> Zuordnungen { get; set; } = [];

        /// Floete taugt nur fuer Marsch (52), Trommel fuer beide, Lyra ist abgeschaltet.
        public List<InstrumententypDto> Typen { get; set; } =
        [
            new(71, "Flöte", 10, true, [new(71, 52)]),
            new(72, "Trommel", 20, true, [new(72, 52), new(72, 53)]),
            new(73, "Lyra", 30, false, [new(73, 52), new(73, 53)]),
            new(74, "Glockenspiel", 40, true, [new(74, 54)]),
        ];

        /// "Ständchen" ist ABGESCHALTET. Ohne einen inaktiven Wert in der Fixture blieben
        /// zwei ausdrueckliche Entscheidungen des Codes ungeprueft: `FreieVortragsarten`
        /// filtert auf `v.Aktiv` (neu zuordnen laesst sich nur ein aktiver Wert), und
        /// `Laden` holt die Liste mit `auchInaktive: true`, damit `Beschreibung` den Namen
        /// einer bestehenden Zuordnung auch dann noch findet (Befund B8 der Nachpruefung).
        public List<StammdatenWertDto> Vortragsarten { get; set; } =
            [new(52, 8, "Marsch", 10, true), new(53, 8, "Konzert", 20, true),
             new(54, 8, "Ständchen", 30, false)];

        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];

        /// Gesetzt heisst: Das Anlegen scheitert an einem Verbindungsabbruch - eine
        /// `HttpRequestException`, KEIN `ApiFehler` (der waere eine abgeschlossene Antwort
        /// mit Fehlerstatus). Das Laden bleibt unberuehrt, sonst stuende das Formular gar
        /// nicht erst da.
        public bool AnlegenBrichtAb { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));
            if (AnlegenBrichtAb && anfrage.Method == HttpMethod.Post)
                throw new HttpRequestException("Verbindung fehlgeschlagen");
            var pfad = anfrage.RequestUri!.AbsolutePath;
            // Der Handler beachtet `?alle=1` wirklich - sonst waere die Entscheidung
            // `auchInaktive: true` in `Laden()` nicht pruefbar: Gaebe er die abgeschaltete
            // Vortragsart auch ohne den Parameter heraus, bliebe ein gestrichenes
            // `auchInaktive` gruen (nachgemessen: genau so war es, Befund B8).
            if (pfad.Contains("/stammdaten/"))
                return Antwort(anfrage.RequestUri!.Query.Contains("alle=1")
                    ? Vortragsarten
                    : [.. Vortragsarten.Where(v => v.Aktiv)]);
            if (pfad.EndsWith("instrumententypen")) return Antwort(Typen);
            if (anfrage.Method == HttpMethod.Get) return Antwort(Zuordnungen);
            return Antwort(new InstrumentenzuordnungDto(1, 4, 52, 71, 2));
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    /// Nur der MudDialogProvider, KEIN MudPopoverProvider: Die Klapplisten-Tests unten
    /// rendern sich ihren eigenen als eigene Wurzel (so wie DateilisteTests es haelt), und
    /// ein zweiter Provider im selben BunitContext wirft - beide melden sich bei derselben
    /// Abschnittskennung an ("There is already a subscriber to the content with the given
    /// section ID 'mud-overlay-to-popover-provider'"). Der eigenstaendige Provider sieht die
    /// Popover dieser Komponente trotzdem: Er haengt am DI-registrierten Popover-Dienst,
    /// nicht an einem Cascading-Wert (siehe SeitenTestBasis.MitDialogen).
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Liste() =>
        Render(b =>
        {
            b.OpenComponent<MudDialogProvider>(0);
            b.CloseComponent();
            b.OpenComponent<Instrumentenzuordnungen>(1);
            b.AddAttribute(2, nameof(Instrumentenzuordnungen.MitgliedId), 4);
            b.CloseComponent();
        });

    [Test]
    public void Zeigt_eine_Zuordnung_als_Satz_aus_Vortragsart_Typ_und_Stimme()
    {
        handler.Zuordnungen = [new(1, 4, 53, 72, 2)];

        var cut = Liste();

        cut.WaitForState(() => cut.Markup.Contains("Trommel"));
        Assert.That(cut.Find("li.fs-zuordnung").TextContent, Does.Contain("Konzert"));
        Assert.That(cut.Find("li.fs-zuordnung").TextContent, Does.Contain("2. Stimme"));
    }

    /// Ein Mitglied spielt je Vortragsart genau ein Instrument - eine bereits belegte
    /// Vortragsart darf nicht noch einmal angeboten werden.
    [Test]
    public void Eine_belegte_Vortragsart_steht_nicht_mehr_zur_Auswahl()
    {
        handler.Zuordnungen = [new(1, 4, 52, 71, 1)];
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("input[name=vortragsart]").Count == 1);

        cut.Find("input[name=vortragsart]").Input("  ");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(klappliste.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim()),
            Is.EqualTo(new[] { "Konzert" }));
    }

    /// Die Typ-Auswahl haengt an der Vortragsart: Fuer "Konzert" taugt nur die Trommel,
    /// die abgeschaltete Lyra faellt ohnehin heraus.
    [Test]
    public void Die_Typ_Auswahl_zeigt_nur_aktive_und_zur_Vortragsart_passende_Typen()
    {
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("input[name=vortragsart]").Count == 1);

        cut.Find("input[name=vortragsart]").Input("Konzert");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();

        cut.Find("input[name=instrumententyp]").Input("  ");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(klappliste.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim()),
            Is.EqualTo(new[] { "Trommel" }));
    }

    /// Zwei Seiten derselben Entscheidung, gemeinsam geprueft, weil sie nur gemeinsam
    /// stimmig sind (Befund B8): Eine abgeschaltete Vortragsart steht NICHT mehr zur
    /// Auswahl - sonst liesse sie sich neu zuordnen, was die Vorlage gar nicht erst
    /// anbietet -, aber eine BESTEHENDE Zuordnung auf sie zeigt trotzdem ihren Namen.
    /// Genommen man `auchInaktive: true` aus `Laden`, stuende dort "#54".
    [Test]
    public void Eine_abgeschaltete_Vortragsart_wird_nicht_mehr_angeboten_aber_weiter_benannt()
    {
        handler.Zuordnungen = [new(1, 4, 54, 74, 1)];
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("li.fs-zuordnung").Count == 1);

        Assert.That(cut.Find("li.fs-zuordnung").TextContent, Does.Contain("Ständchen"),
            "Die bestehende Zuordnung behaelt ihren Namen, auch wenn der Wert abgeschaltet ist.");

        cut.Find("input[name=vortragsart]").Input("  ");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(klappliste.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim()),
            Is.EqualTo(new[] { "Marsch", "Konzert" }),
            "Neu zuordnen laesst sich nur ein aktiver Wert.");
    }

    /// Wechselt die Vortragsart, passt der bisher gewaehlte Typ womoeglich nicht mehr - er
    /// muss zurueckgesetzt werden, sonst ginge er so hinaus. Bis hierher wechselte kein Test
    /// die Vortragsart ein zweites Mal, und ein gestrichenes `instrumententypId = null`
    /// blieb gruen (Befund B8). Die Fixture ist dafuer gebaut: Floete taugt fuer Marsch,
    /// nicht fuer Konzert.
    [Test]
    public void Ein_Wechsel_der_Vortragsart_setzt_den_Instrumententyp_zurueck()
    {
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("input[name=vortragsart]").Count == 1);

        cut.Find("input[name=vortragsart]").Input("Marsch");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();
        cut.Find("input[name=instrumententyp]").Input("Flöte");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();
        cut.WaitForState(() => cut.Find("input[name=instrumententyp]").GetAttribute("value") == "Flöte");

        cut.Find("input[name=vortragsart]").Input("Konzert");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item")
            .Any(e => e.TextContent.Trim() == "Konzert"));
        klappliste.FindAll("div.mud-list-item").First(e => e.TextContent.Trim() == "Konzert").Click();

        cut.WaitForState(() => cut.Find("input[name=instrumententyp]").GetAttribute("value") == "");
        Assert.That(cut.Find("form.fs-zuordnung-neu button[type=submit]").HasAttribute("disabled"), Is.True,
            "Ohne gewaehlten Typ laesst sich nicht absenden - der alte Typ ist wirklich weg.");
    }

    [Test]
    public void Eine_neue_Zuordnung_geht_mit_Vortragsart_Typ_und_Stimme_hinaus()
    {
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("input[name=vortragsart]").Count == 1);

        cut.Find("input[name=vortragsart]").Input("Marsch");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();

        cut.Find("input[name=instrumententyp]").Input("Flöte");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();

        cut.Find("input[name=stimme]").Change("2");
        cut.Find("form.fs-zuordnung-neu").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Post));
        var post = handler.Anfragen.Last(a => a.V == HttpMethod.Post);
        Assert.That(post.A, Is.EqualTo("/api/mitglieder/4/instrumentenzuordnungen"));
        Assert.That(post.R, Does.Contain("\"vortragsartId\":52"));
        Assert.That(post.R, Does.Contain("\"instrumententypId\":71"));
        Assert.That(post.R, Does.Contain("\"stimme\":2"));

        // Auch das Anlegen meldet - wortgleich zur Vorlage
        // (InstrumentenzuordnungList.tsx:93), Befund S1-5. Bis zur Nachbesserung meldete
        // nur das Entfernen, und die Zeile erschien stumm am Listenende.
        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        Assert.That(snackbar.ShownSnackbars.Select(s => s.Message?.ToString()),
            Has.Some.EqualTo("Instrumentenzuordnung angelegt."));
    }

    [Test]
    public void Das_Entfernen_fragt_nach_und_schickt_dann_DELETE()
    {
        handler.Zuordnungen = [new(1, 4, 53, 72, 2)];
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("li.fs-zuordnung").Count == 1);

        cut.FindAll("button").First(b => b.TextContent.Contains("Entfernen")).Click();

        cut.WaitForState(() => cut.FindAll("form.fs-rueckfrage").Count == 1);
        Assert.That(handler.Anfragen.Any(a => a.V == HttpMethod.Delete), Is.False);

        cut.Find("form.fs-rueckfrage").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Delete));
        Assert.That(handler.Anfragen.Last(a => a.V == HttpMethod.Delete).A,
            Is.EqualTo("/api/instrumentenzuordnungen/1"));
    }

    /// Ein Verbindungsabbruch beim Anlegen blieb voellig stumm: `Hinzufuegen` haengt an
    /// `EditForm.OnValidSubmit` und fing nur `ApiFehler` - eine `HttpRequestException` lief
    /// aus dem Ereignis-Handler in Blazors Sammelbehandlung, also in das
    /// blazor-error-ui-Band ("Reload"); es gibt kein ErrorBoundary im Projekt. Der Benutzer
    /// sah nichts und wusste nicht, ob es geklappt hat (Befund B4 der Nachpruefung).
    /// Die Meldung ist wortgleich zu RueckfrageDialog.
    [Test]
    public void Ein_Verbindungsabbruch_beim_Anlegen_wird_gemeldet()
    {
        handler.AnlegenBrichtAb = true;
        var klappliste = Render<MudPopoverProvider>();
        var cut = Liste();
        cut.WaitForState(() => cut.FindAll("input[name=vortragsart]").Count == 1);

        cut.Find("input[name=vortragsart]").Input("Marsch");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();
        cut.Find("input[name=instrumententyp]").Input("Flöte");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();

        cut.Find("form.fs-zuordnung-neu").Submit();

        cut.WaitForState(() => cut.FindAll("div.mud-alert").Count > 0);
        Assert.That(cut.Find("div.mud-alert").TextContent,
            Does.Contain("Das hat nicht geklappt. Bitte später noch einmal versuchen."));
    }

    /// Die drei Listen haengen nicht voneinander ab und gehen deshalb GLEICHZEITIG hinaus.
    /// Sie lagen bis hierher als einziger Teil des Moduls hintereinander - drei Umlaeufe
    /// statt einem, und zwar bei jedem Oeffnen einer Mitgliederseite, weil die Zuordnungen
    /// im ersten Reiter stehen (Befund B16 der Nachpruefung). Liste und Formular des
    /// Mitglieds begruenden `Task.WhenAll` an derselben Stelle ausfuehrlich, die Vorlage
    /// benutzt hier `Promise.all`.
    ///
    /// Gemessen wird der HOECHSTSTAND gleichzeitig offener Anfragen, nicht ihre Zahl: Dass
    /// drei Adressen abgefragt werden, gilt in beiden Faellen. Das Tor oeffnet erst, wenn
    /// drei Anfragen zugleich anstehen - sequenziell liefe jede in ihre
    /// Zeitueberschreitung, der Hoechststand bliebe 1 und der Test rot (nachgemessen).
    [Test]
    public void Die_drei_Listen_gehen_gleichzeitig_hinaus()
    {
        var tor = new TorHandler();
        Services.AddSingleton(ApiMit(tor));

        var cut = Liste();

        cut.WaitForState(() => cut.Markup.Contains("Noch keine Instrumentenzuordnungen vorhanden."));
        Assert.That(tor.Hoechststand, Is.EqualTo(3),
            "Alle drei Anfragen muessen zugleich offen sein.");
    }

    /// Laesst jede Anfrage warten, bis DREI zugleich anstehen - und haelt dabei fest, wie
    /// viele es hoechstens waren. Die Zeitueberschreitung ist die Reissleine fuer den
    /// sequenziellen Fall: Ohne sie bliebe der Test haengen statt rot zu werden.
    private sealed class TorHandler : HttpMessageHandler
    {
        private readonly TaskCompletionSource tor = new();
        private int laufend;
        private int hoechststand;

        public int Hoechststand => Volatile.Read(ref hoechststand);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var jetzt = Interlocked.Increment(ref laufend);
            int alt;
            while ((alt = Volatile.Read(ref hoechststand)) < jetzt
                   && Interlocked.CompareExchange(ref hoechststand, jetzt, alt) != alt) { }
            if (jetzt >= 3) tor.TrySetResult();
            try { await tor.Task.WaitAsync(TimeSpan.FromSeconds(2), ct); }
            catch (TimeoutException) { /* sequenziell - der Hoechststand sagt es dem Test */ }
            Interlocked.Decrement(ref laufend);

            var pfad = anfrage.RequestUri!.AbsolutePath;
            object inhalt = pfad.Contains("/stammdaten/") ? new List<StammdatenWertDto>()
                : pfad.EndsWith("instrumententypen") ? new List<InstrumententypDto>()
                : new List<InstrumentenzuordnungDto>();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(inhalt, inhalt.GetType(), options: JsonVertrag.Optionen),
            };
        }
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = Liste();

        cut.WaitForState(() => cut.Markup.Contains("Die Daten konnten nicht geladen werden."));
        Assert.Pass();
    }
}
