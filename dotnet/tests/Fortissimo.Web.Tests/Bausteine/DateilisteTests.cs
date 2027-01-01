using System.Text.RegularExpressions;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Bausteine;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class DateilisteTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<DateianhangDto> Dateien { get; set; } = [];
        /// Zwei Kategorien seit Teilplan 4e: Mit nur einer koennte der Kategoriefilter
        /// nichts unterscheiden und waere in beide Richtungen gruen.
        public List<StammdatenWertDto> Kategorien { get; set; } =
            [new(9, 4, "Noten", 10, true), new(12, 4, "Satzung", 20, true)];
        public List<(HttpMethod V, string A, string R)> Anfragen { get; } = [];

        /// Gesetzt heisst: Der POST antwortet mit diesem Stand und dieser Meldung, in der
        /// Form, die FehlerMiddleware liefert - `{ statusCode, message, error }`.
        public (HttpStatusCode Stand, string Meldung)? PostFehler { get; set; }

        /// Wie `PostFehler`, aber nur für Dateien mit diesem Namen: Der Name wird im Multipart-Rumpf gesucht.
        public Dictionary<string, (HttpStatusCode Stand, string Meldung)> PostFehlerJeDatei { get; } = [];

        /// Dateinamen, bei denen der POST mit einem Verbindungsabbruch endet (eine `HttpRequestException`).
        public HashSet<string> PostNetzfehlerJeDatei { get; } = [];

        /// Gesetzt heißt: Jeder POST wartet, bis das Tor geöffnet wird - so bleibt ein Durchgang mitten im Lauf stehen.
        public TaskCompletionSource? PostTor { get; set; }

        /// Ein Verbindungsabbruch beim Loeschen: eine HttpRequestException, KEIN ApiFehler -
        /// genau der Fall, den `DateiLoeschenDialog` vor Befund B9 nicht fing (seit
        /// Teilplan 4c/Aufgabe 6 faengt ihn `RueckfrageDialog`, der ihn abgeloest hat).
        public bool NetzfehlerBeimLoeschen { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            Anfragen.Add((anfrage.Method, anfrage.RequestUri!.PathAndQuery, rumpf));
            if (anfrage.Method == HttpMethod.Delete && NetzfehlerBeimLoeschen)
                throw new HttpRequestException("Verbindung fehlgeschlagen");
            if (anfrage.RequestUri!.AbsolutePath.Contains("/stammdaten/")) return Antwort(Kategorien);
            // Feste, wiedererkennbare Bytes statt der JSON-Liste: [4, 5, 6] ist base64
            // "BAUG". Erst damit laesst sich zusichern, dass `speichere` den INHALT
            // bekommt und nicht irgendetwas (Befund B4).
            if (anfrage.RequestUri!.AbsolutePath.Contains("/download"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([4, 5, 6]) };
            if (anfrage.Method == HttpMethod.Post)
            {
                if (PostTor is { } tor) await tor.Task;
                if (PostNetzfehlerJeDatei.Any(n => rumpf.Contains($"filename=\"{n}\"") || rumpf.Contains($"filename={n}")))
                    throw new HttpRequestException("Verbindung fehlgeschlagen");
                var jeDatei = PostFehlerJeDatei.Where(e => rumpf.Contains($"filename=\"{e.Key}\"") || rumpf.Contains($"filename={e.Key}")).ToList();
                if (jeDatei.Count > 0)
                    return new HttpResponseMessage(jeDatei[0].Value.Stand)
                    {
                        Content = JsonContent.Create(
                            new { statusCode = (int)jeDatei[0].Value.Stand, message = jeDatei[0].Value.Meldung, error = "Payload Too Large" },
                            options: JsonVertrag.Optionen),
                    };
                if (PostFehler is { } f)
                    return new HttpResponseMessage(f.Stand)
                    {
                        Content = JsonContent.Create(
                            new { statusCode = (int)f.Stand, message = f.Meldung, error = "Payload Too Large" },
                            options: JsonVertrag.Optionen),
                    };
                return Antwort(Dateien.FirstOrDefault() ?? Anhang());
            }
            return Antwort(Dateien);
        }

        private static HttpResponseMessage Antwort<T>(T inhalt) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(inhalt, options: JsonVertrag.Optionen) };
    }

    /// Seit v3.1.0 traegt der Anhang eine LISTE von Verknuepfungen. `weitere` haengt ihn
    /// zusaetzlich woanders an - dafuer zeigt die Liste unter der Zeile "Hängt außerdem an".
    private static DateianhangDto Anhang(int id = 1, string name = "probe.pdf", int groesse = 2048,
        (string Typ, int Id)? weitere = null) =>
        new(id, name, "application/pdf", groesse, "key", 9, null,
            new DateTime(2026, 2, 1, 9, 0, 0, DateTimeKind.Utc),
            [new VerknuepfungZeileDto(100 + id, "Mitglied", 4),
             .. weitere is { } w ? new[] { new VerknuepfungZeileDto(200 + id, w.Typ, w.Id) } : []]);

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<Dateiliste> Gerendert() =>
        Render<Dateiliste>(p => p.Add(d => d.EntityType, "Mitglied").Add(d => d.EntityId, 4));

    /// Zwei Dateien mit verschiedenen Groessen, und jede Groesse an IHRER Zeile: Mit einer
    /// einzigen Datei und `cut.Markup, Does.Contain("2,0 kB")` sagte der Test nicht, ob die
    /// Groesse zu diesem Dateinamen gehoert - ein an die falsche Zeile gehaengter Wert
    /// blieb unbemerkt. Dieselbe Schwaeche wie S2-7; im selben Durchgang mitgezogen.
    [Test]
    public void Fragt_die_Anhaenge_der_Entitaet_ab()
    {
        handler.Dateien = [Anhang(), Anhang(2, "scan.pdf", groesse: 512)];

        var cut = Gerendert();

        // `div.fs-dateizeile`, nicht `li.…`: MudListItem rendert trotz seines Namens ein
        // <div>, kein <li> (nachgemessen am 2026-09-11). Die beiden Unterlisten am Mitglied
        // sind echte <ul>/<li> und werden deshalb dort mit `li.fs-zuordnung` gesucht.
        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 2);
        var zeilen = cut.FindAll("div.fs-dateizeile").Select(e => e.TextContent).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(handler.Anfragen.Any(a => a.A == "/api/dateianhaenge?entityType=Mitglied&entityId=4"), Is.True);
            Assert.That(zeilen[0], Does.Contain("probe.pdf").And.Contain("2,0 kB"));
            Assert.That(zeilen[1], Does.Contain("scan.pdf").And.Contain("512 B"));
        });
    }

    [Test]
    public void Ohne_Entitaet_werden_die_freien_Dateien_gefragt()
    {
        Render<Dateiliste>(p => p.Add(d => d.EntityType, (string?)null).Add(d => d.EntityId, (int?)null));

        Assert.That(handler.Anfragen.Any(a => a.A == "/api/dateianhaenge?nurFreie=true"), Is.True);
    }

    /// Ein Multipart-Feld im Drahtformat: Feldname, Leerzeile, Wert. Die Anfuehrungszeichen
    /// um den Namen sind versionsabhaengig optional - .NET 10 schreibt `name=kategorieId`
    /// ohne, aeltere Fassungen mit (nachgemessen am 2026-09-11 gegen genau die
    /// `MultipartFormDataContent`-Konstruktion aus `Api.DateianhangHochladen`).
    private static string Feld(string name) => $"name=\"?{name}\"?\r\n\r\n";

    /// SABOTAGE, gegen die die alte Fassung dieses Tests gruen blieb: In
    /// `Dateiliste.Hochladen` `kategorie` durch eine Konstante ersetzen
    /// (`… , 1, EntityType, EntityId)`). Die alte Fassung sicherte `Does.Contain("9")` auf
    /// dem **ganzen** Multipart-Rumpf zu - und darin steht die Ziffer 9 schon wegen der
    /// GUID-Grenze fast immer. Die drei losen `Does.Contain` belegten ausserdem nie, dass
    /// `9` der Wert zu `kategorieId` war. Jetzt haengt jede Zusicherung an ihrem Feld;
    /// die Gegenprobe am Ende macht das Mitlaufen der Ziffer aus der Grenze unschaedlich.
    [Test]
    public void Die_hochgeladene_Datei_geht_mit_Kategorie_und_Entitaet_hinaus()
    {
        var klappliste = Render<MudBlazor.MudPopoverProvider>();
        var cut = Gerendert();
        cut.WaitForState(() => cut.FindAll("input[type=file]").Count == 1);

        cut.Find("input[name=kategorie]").Input("Noten");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();

        cut.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromText("Notenzeile", "probe.pdf", contentType: "application/pdf"));

        cut.WaitForState(() => cut.FindAll("button:not([disabled])").Any(b => b.TextContent.Contains("Hochladen")));
        cut.FindAll("button").First(b => b.TextContent.Contains("Hochladen")).Click();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Post));
        var post = handler.Anfragen.Last(a => a.V == HttpMethod.Post);
        Assert.Multiple(() =>
        {
            Assert.That(post.A, Is.EqualTo("/api/dateianhaenge"));
            Assert.That(post.R, Does.Match("name=\"?datei\"?; filename=\"?probe\\.pdf\"?"));
            Assert.That(post.R, Does.Match(Feld("kategorieId") + "9\r\n"), "die GEKLICKTE Kategorie");
            Assert.That(post.R, Does.Match(Feld("entityType") + "Mitglied\r\n"));
            Assert.That(post.R, Does.Match(Feld("entityId") + "4\r\n"));
            // Gegenprobe: eine fest verdrahtete 1 darf nicht durchgehen.
            Assert.That(post.R, Does.Not.Match(Feld("kategorieId") + "1\r\n"));
        });
    }

    /// Die Oberflaeche setzt KEINEN eigenen Groessendeckel (siehe Schritt 8): Die Grenze
    /// zieht `DateianhaengeService` mit 413 und der Meldung "Datei ist zu gross (maximal
    /// N MB)". Dieser Test sichert den Weg dieser Meldung bis in die Snackbar - `catch
    /// (ApiFehler)` muss VOR dem breiten `catch (Exception)` stehen, sonst erschiene die
    /// nichtssagende Ersatzmeldung und niemand wuesste, warum die Datei abgelehnt wurde.
    ///
    /// SABOTAGE, gegen die dieser Test rot wird: den `catch (ApiFehler)`-Zweig streichen.
    [Test]
    public void Bei_413_erscheint_die_Meldung_des_Servers_nicht_die_Ersatzmeldung()
    {
        handler.PostFehler = (HttpStatusCode.RequestEntityTooLarge, "Datei ist zu groß (maximal 100 MB)");
        var klappliste = Render<MudBlazor.MudPopoverProvider>();
        var cut = Gerendert();
        cut.WaitForState(() => cut.FindAll("input[type=file]").Count == 1);

        cut.Find("input[name=kategorie]").Input("Noten");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();

        cut.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromText("Notenzeile", "probe.pdf", contentType: "application/pdf"));
        cut.WaitForState(() => cut.FindAll("button:not([disabled])").Any(b => b.TextContent.Contains("Hochladen")));
        cut.FindAll("button").First(b => b.TextContent.Contains("Hochladen")).Click();

        // `ISnackbar.ShownSnackbars` ist der einzige beobachtbare Ort: `Rueckmeldung` legt
        // dort ab, und `MitDialogen` rendert bewusst keinen MudSnackbarProvider.
        // Nachgemessen am 2026-09-11: `Snackbar.Message` traegt genau den uebergebenen Satz.
        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any());
        var meldungen = snackbar.ShownSnackbars.Select(s => s.Message?.ToString()).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(meldungen, Has.Some.Contain("Datei ist zu groß (maximal 100 MB)"));
            Assert.That(meldungen, Has.None.EqualTo("Die Datei konnte nicht hochgeladen werden."));
        });
    }

    /// Wählt die Kategorie „Noten“, lädt die Dateien ins Dateifeld und klickt „Hochladen“.
    private IRenderedComponent<Dateiliste> MitDateienHochgeladen(params string[] namen)
    {
        var klappliste = Render<MudBlazor.MudPopoverProvider>();
        var cut = Gerendert();
        cut.WaitForState(() => cut.FindAll("input[type=file]").Count == 1);

        cut.Find("input[name=kategorie]").Input("Noten");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();

        cut.FindComponent<InputFile>().UploadFiles(
            [.. namen.Select(n => InputFileContent.CreateFromText("Inhalt " + n, n, contentType: "application/pdf"))]);
        cut.WaitForState(() => cut.FindAll("button:not([disabled])").Any(b => b.TextContent.Contains("Hochladen")));
        cut.FindAll("button").First(b => b.TextContent.Contains("Hochladen")).Click();
        return cut;
    }

    private List<string> Meldungen() =>
        [.. Services.GetRequiredService<ISnackbar>().ShownSnackbars.Select(s => s.Message?.ToString() ?? "")];

    private int Posts => handler.Anfragen.Count(a => a.V == HttpMethod.Post);

    private int Listenabfragen => handler.Anfragen.Count(a => a.V == HttpMethod.Get && a.A == "/api/dateianhaenge?entityType=Mitglied&entityId=4");

    /// Mehrere Dateien gehen einzeln, in Auswahlreihenfolge und alle mit der gewählten Kategorie hinaus.
    [Test]
    public void Mehrere_Dateien_gehen_einzeln_mit_derselben_Kategorie_hinaus()
    {
        var cut = MitDateienHochgeladen("eins.pdf", "zwei.pdf", "drei.pdf");

        cut.WaitForState(() => Meldungen().Contains("3 Dateien hochgeladen."));
        var posts = handler.Anfragen.Where(a => a.V == HttpMethod.Post).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(posts, Has.Count.EqualTo(3));
            Assert.That(posts.Select(p => Regex.Match(p.R, "filename=\"?([^\";\r\n]+)").Groups[1].Value),
                Is.EqualTo(new[] { "eins.pdf", "zwei.pdf", "drei.pdf" }));
            Assert.That(posts.All(p => Regex.IsMatch(p.R, Feld("kategorieId") + "9\r\n")), Is.True);
            Assert.That(cut.Find("input[name=kategorie]").GetAttribute("value"), Is.Null.Or.Empty);
        });
    }

    /// Scheitert eine Datei mitten im Durchgang, laufen die übrigen weiter, und die Meldung nennt genau diese eine.
    [Test]
    public void Eine_gescheiterte_Datei_stoppt_den_Durchgang_nicht()
    {
        handler.PostFehlerJeDatei["zwei.pdf"] = (HttpStatusCode.RequestEntityTooLarge, "Datei ist zu groß (maximal 100 MB)");

        var cut = MitDateienHochgeladen("eins.pdf", "zwei.pdf", "drei.pdf");

        cut.WaitForState(() => Meldungen().Any(m => m.StartsWith("2 von 3")));
        Assert.Multiple(() =>
        {
            Assert.That(Posts, Is.EqualTo(3));
            Assert.That(Meldungen(), Has.Some.EqualTo(
                "2 von 3 Dateien hochgeladen. Nicht hochgeladen: zwei.pdf (Datei ist zu groß (maximal 100 MB))."));
            Assert.That(Listenabfragen, Is.EqualTo(2), "einmal beim Öffnen, einmal am Ende des Durchgangs");
        });
    }

    /// Ein Verbindungsabbruch ist kein `ApiFehler` und stoppt den Durchgang trotzdem nicht.
    [Test]
    public void Ein_Netzfehler_bei_einer_Datei_stoppt_den_Durchgang_nicht()
    {
        handler.PostNetzfehlerJeDatei.Add("eins.pdf");

        var cut = MitDateienHochgeladen("eins.pdf", "zwei.pdf");

        cut.WaitForState(() => Meldungen().Any(m => m.StartsWith("1 von 2")));
        Assert.Multiple(() =>
        {
            Assert.That(Posts, Is.EqualTo(2));
            Assert.That(Meldungen(), Has.Some.EqualTo("1 von 2 Dateien hochgeladen. Nicht hochgeladen: eins.pdf (Verbindung fehlgeschlagen)."));
        });
    }

    /// Scheitern alle Dateien, bleibt die Kategorie stehen, damit sich der Versuch wiederholen lässt.
    [Test]
    public void Scheitern_alle_Dateien_bleibt_die_Kategorie_stehen()
    {
        handler.PostFehler = (HttpStatusCode.RequestEntityTooLarge, "Datei ist zu groß (maximal 100 MB)");

        var cut = MitDateienHochgeladen("eins.pdf", "zwei.pdf");

        cut.WaitForState(() => Meldungen().Any(m => m.StartsWith("0 von 2")));
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("input[name=kategorie]").GetAttribute("value"), Is.EqualTo("Noten"));
            Assert.That(Listenabfragen, Is.EqualTo(1), "ohne Erfolg gibt es nichts neu zu laden");
        });
    }

    /// Doppelte Dateinamen sind erlaubt: beide Dateien werden hochgeladen.
    [Test]
    public void Gleiche_Dateinamen_werden_beide_hochgeladen()
    {
        var cut = MitDateienHochgeladen("a.pdf", "a.pdf");

        cut.WaitForState(() => Meldungen().Contains("2 Dateien hochgeladen."));
        Assert.That(Posts, Is.EqualTo(2));
    }

    /// Die Auswahl wird nicht bei zehn Dateien abgeschnitten (Vorgabe von MudBlazor).
    [Test]
    public void Mehr_als_zehn_Dateien_werden_nicht_abgeschnitten()
    {
        var namen = Enumerable.Range(1, 12).Select(i => $"datei{i}.pdf").ToArray();

        var cut = MitDateienHochgeladen(namen);

        cut.WaitForState(() => Meldungen().Contains("12 Dateien hochgeladen."));
        Assert.That(Posts, Is.EqualTo(12));
    }

    /// Mitten im Durchgang zeigt der Knopf den Fortschritt, und das Dateifeld ist gesperrt: Eine neue Wahl
    /// ersetzte sonst die laufende und ginge am Ende stillschweigend verloren.
    [Test]
    public void Waehrend_des_Hochladens_zeigt_der_Knopf_den_Fortschritt_und_das_Dateifeld_ist_gesperrt()
    {
        handler.PostTor = new TaskCompletionSource();

        var cut = MitDateienHochgeladen("eins.pdf", "zwei.pdf");

        cut.WaitForState(() => cut.FindAll("button").Any(b => b.TextContent.Contains("Lade hoch: 1 von 2")));
        Assert.That(cut.Find("input[type=file]").HasAttribute("disabled"), Is.True);

        handler.PostTor.SetResult();
        cut.WaitForState(() => Meldungen().Contains("2 Dateien hochgeladen."));
        cut.WaitForState(() => !cut.Find("input[type=file]").HasAttribute("disabled"));
    }

    /// Ein voller Erfolg wird als Erfolg gemeldet.
    [Test]
    public void Vollerfolg_wird_als_Erfolg_gemeldet()
    {
        var cut = MitDateienHochgeladen("eins.pdf");

        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any(s => s.Message?.ToString() == "Datei hochgeladen."));
        Assert.That(snackbar.ShownSnackbars.Single(s => s.Message?.ToString() == "Datei hochgeladen.").Severity, Is.EqualTo(Severity.Success));
    }

    /// Ein Teilausfall wird als Fehler gemeldet, nicht als Erfolg.
    [Test]
    public void Teilausfall_wird_als_Fehler_gemeldet()
    {
        handler.PostFehlerJeDatei["zwei.pdf"] = (HttpStatusCode.RequestEntityTooLarge, "zu groß");

        var cut = MitDateienHochgeladen("eins.pdf", "zwei.pdf");

        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => Meldungen().Any(m => m.StartsWith("1 von 2")));
        Assert.That(snackbar.ShownSnackbars.Single(s => s.Message?.ToString()!.StartsWith("1 von 2") == true).Severity, Is.EqualTo(Severity.Error));
    }

    /// Solange keine Kategorie gewählt ist, meldet das Feld sie als fehlend - schon vor der ersten
    /// Berührung (V-06). Mit der Wahl verschwindet die Meldung.
    [Test]
    public void Ohne_Kategorie_meldet_das_Feld_sie_als_fehlend_bis_eine_gewaehlt_ist()
    {
        var klappliste = Render<MudBlazor.MudPopoverProvider>();
        var cut = Gerendert();
        cut.WaitForState(() => cut.FindAll("input[type=file]").Count == 1);

        Assert.That(cut.Markup, Does.Contain("Kategorie ist erforderlich"));

        cut.Find("input[name=kategorie]").Input("Noten");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();

        cut.WaitForState(() => !cut.Markup.Contains("Kategorie ist erforderlich"));
    }

    /// Nach einem erfolgreichen Durchgang ruht die Meldung (siehe oben); mit der nächsten
    /// gewählten Datei kommt sie zurück, denn jetzt fehlt die Kategorie wieder wirklich.
    [Test]
    public void Nach_dem_Hochladen_meldet_eine_neue_Datei_die_fehlende_Kategorie_wieder()
    {
        var cut = MitDateienHochgeladen("eins.pdf");
        cut.WaitForState(() => Meldungen().Contains("Datei hochgeladen."));
        cut.WaitForState(() => !cut.Markup.Contains("Kategorie ist erforderlich"));

        cut.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromText("Notenzeile", "zwei.pdf", contentType: "application/pdf"));

        cut.WaitForState(() => cut.Markup.Contains("Kategorie ist erforderlich"));
    }

    /// Nacheinander hineingezogene (oder gewählte) Dateien sammeln sich: Die zweite ersetzt die erste nicht.
    [Test]
    public void Nacheinander_gewaehlte_Dateien_werden_alle_hochgeladen()
    {
        var klappliste = Render<MudBlazor.MudPopoverProvider>();
        var cut = Gerendert();
        cut.WaitForState(() => cut.FindAll("input[type=file]").Count == 1);
        cut.Find("input[name=kategorie]").Input("Noten");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();

        foreach (var name in new[] { "eins.pdf", "zwei.pdf" })
            cut.FindComponent<InputFile>().UploadFiles(
                InputFileContent.CreateFromText("Inhalt " + name, name, contentType: "application/pdf"));
        cut.WaitForState(() => cut.FindAll("button:not([disabled])").Any(b => b.TextContent.Contains("Hochladen")));
        cut.FindAll("button").First(b => b.TextContent.Contains("Hochladen")).Click();

        cut.WaitForState(() => Meldungen().Count > 0);
        Assert.That(Meldungen(), Has.Some.EqualTo("2 Dateien hochgeladen."));
    }

    /// Das Dateifeld sagt selbst, dass man Dateien auch hineinziehen kann.
    [Test]
    public void Das_Dateifeld_nennt_Ziehen_und_Klicken()
    {
        var cut = Gerendert();

        cut.WaitForState(() => cut.FindAll("input[type=file]").Count == 1);
        Assert.That(cut.Markup, Does.Contain("Dateien hierher ziehen oder klicken"));
    }

    [Test]
    public void Das_Loeschen_fragt_nach_und_schickt_dann_DELETE()
    {
        handler.Dateien = [Anhang()];
        var cut = MitDialogen<Dateiliste>();

        cut.WaitForState(() => cut.Markup.Contains("probe.pdf"));
        // Ueber die Zeile, nicht ueber den blossen Knopftext: Seit der Dateiname selbst ein
        // Knopf ist, traefe ein Dateiname mit "Löschen" darin sonst zuerst.
        cut.FindAll("div.fs-dateizeile button").Single(b => b.TextContent.Contains("Löschen")).Click();

        cut.WaitForState(() => cut.FindAll("form.fs-rueckfrage").Count == 1);
        Assert.That(handler.Anfragen.Any(a => a.V == HttpMethod.Delete), Is.False,
            "Vor dem Bestaetigen darf nichts geloescht werden.");

        cut.Find("form.fs-rueckfrage").Submit();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Delete));
        Assert.That(handler.Anfragen.Last(a => a.V == HttpMethod.Delete).A, Is.EqualTo("/api/dateianhaenge/1"));
    }

    /// Entschiedener Punkt der Nachpruefung: Der Dateiname ist anklickbar und laedt herunter.
    /// Die Plan-Prosa versprach das ("ein Klick laedt die Datei herunter"), der Codeblock
    /// rendert einen blossen MudText - nicht anklickbar, nicht fokussierbar. Die Vorlage
    /// (AttachmentList.tsx) hat dort ein echtes <button>.
    ///
    /// SEIT TEILPLAN 4e traegt dieser Test eine SONSTIGE Datei statt eines PDF: Der Klick
    /// auf den Namen tut jetzt das Naheliegendste, und fuer ein PDF ist das die Vorschau,
    /// nicht der Download (siehe `Der_Klick_auf_ein_PDF_oeffnet_die_Vorschau…`). Die
    /// Zusicherung dieses Tests ist unveraendert geblieben und nur auf den Fall
    /// zugeschnitten, in dem sie noch gilt - zellengenau nachgeschaerft, nicht gestrichen.
    /// Was hier haengt und sonst nirgends: dass der ERSTE Knopf der Zeile der Name ist.
    ///
    /// Der Knopf wird ueber die Zeile gesucht, nicht ueber seinen Text: Die Zeile traegt
    /// jetzt vier Knoepfe, und ein Dateiname, der "Löschen" enthaelt, traefe sonst zuerst.
    [Test]
    public void Ein_Klick_auf_den_Dateinamen_laedt_die_Datei_herunter()
    {
        handler.Dateien = [Medien(23, "Anschreiben.docx", "application/msword", 9)];
        var cut = Gerendert();

        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 1);
        var name = cut.FindAll("div.fs-dateizeile button").First();
        Assert.That(name.TextContent, Does.Contain("Anschreiben.docx"), "Der erste Knopf der Zeile ist der Name.");

        name.Click();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.A.Contains("download")));
        Assert.That(handler.Anfragen.Last(a => a.A.Contains("download")).A,
            Is.EqualTo("/api/dateianhaenge/23/download"));
    }

    /// Entschiedener Punkt der Nachpruefung: Die Kategorie wird nach dem Hochladen
    /// zurueckgesetzt, wie in der Vorlage (setKategorieId(null) neben setPendingFile(null)).
    /// Eine stillschweigend uebernommene Kategorie legt die naechste Datei falsch ab, und
    /// das merkt niemand.
    [Test]
    public void Nach_dem_Hochladen_ist_die_Kategorie_wieder_leer()
    {
        var klappliste = Render<MudBlazor.MudPopoverProvider>();
        var cut = Gerendert();
        cut.WaitForState(() => cut.FindAll("input[type=file]").Count == 1);

        cut.Find("input[name=kategorie]").Input("Noten");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();
        cut.WaitForState(() => cut.Find("input[name=kategorie]").GetAttribute("value") == "Noten");

        cut.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromText("Notenzeile", "probe.pdf", contentType: "application/pdf"));
        cut.WaitForState(() => cut.FindAll("button:not([disabled])").Any(b => b.TextContent.Contains("Hochladen")));
        cut.FindAll("button").First(b => b.TextContent.Contains("Hochladen")).Click();

        cut.WaitForState(() => handler.Anfragen.Any(a => a.V == HttpMethod.Post));
        cut.WaitForState(() => string.IsNullOrEmpty(cut.Find("input[name=kategorie]").GetAttribute("value")));
        Assert.That(cut.FindAll("button:not([disabled])").Any(b => b.TextContent.Contains("Hochladen")), Is.False,
            "Ohne Kategorie und ohne Datei ist auch der Knopf wieder gesperrt.");
    }

    /// Befund B3 der Handpruefung: Der Dateiname steht seit der Korrekturrunde zu Aufgabe 2 in
    /// einem `MudButton` (richtig - nur ein echtes <button> ist per Tabulator erreichbar), und
    /// MudBlazor gibt jedem Knopf `text-transform: uppercase`. Gemessen im Browser:
    /// `textContent` = "pruefung-2mb.bin", `innerText` = "PRUEFUNG-2MB.BIN"; an einem echten
    /// Notenarchiv-Anhang "WEGWEISER D1-D2-D3.PDF". Ein Dateiname ist ein Eigenname, die
    /// Gross-/Kleinschreibung gehoert zur Angabe.
    ///
    /// Im Test pruefbar ist die Klasse, die die Umwandlung abschaltet (bUnit rechnet kein CSS
    /// aus); dass die Anzeige danach stimmt, ist im Browser nachgemessen.
    [Test]
    public void Der_Dateiname_wird_nicht_in_Grossbuchstaben_gesetzt()
    {
        handler.Dateien = [Anhang(2, "Wegweiser D1-D2-D3.pdf")];

        var cut = Gerendert();

        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 1);
        var name = cut.FindAll("div.fs-dateizeile button").First();
        Assert.Multiple(() =>
        {
            Assert.That(name.TextContent.Trim(), Is.EqualTo("Wegweiser D1-D2-D3.pdf"));
            Assert.That(name.ClassList, Does.Contain("fs-dateiname"),
                "Ohne diese Klasse setzt MudBlazors text-transform den Eigennamen in Versalien.");
        });
    }

    /// Befund B4 der Handpruefung: `MudFileUpload Hidden="false"` rendert das native
    /// <input type=file> UND zusaetzlich MudBlazors eingebauten Ausloeser - einen blauen Knopf
    /// mit der Aufschrift "Browse files". Zwei Bedienelemente fuer dieselbe Sache, eines davon
    /// englisch in einer durchgehend deutschen Oberflaeche. Der leere `CustomContent`-Block in
    /// Dateiliste.razor schaltet den eingebauten Ausloeser ab; das native Feld bleibt.
    [Test]
    public void Der_Dateiwaehler_steht_genau_einmal_da_und_nicht_auf_Englisch()
    {
        var cut = Gerendert();

        cut.WaitForState(() => cut.FindAll("input[type=file]").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("div.mud-file-upload button"), Is.Empty,
                "Neben dem nativen Feld darf kein zweiter Ausloeser stehen.");
            Assert.That(cut.Markup, Does.Not.Contain("Browse files"));
        });
    }

    /// Befund B5 der Handpruefung: Nach einem erfolgreichen Hochladen stand
    /// "Kategorie ist erforderlich" in Rot neben der gruenen Meldung "Datei hochgeladen." -
    /// Folge des beabsichtigten Zuruecksetzens der Kategorie (siehe den Test darueber). Das
    /// Leeren bleibt; was dazukommt, ist das Zuruecksetzen des Pruefzustands. Der Benutzer hat
    /// nichts uebergangen, also darf ihm auch nichts vorgeworfen werden.
    [Test]
    public void Nach_dem_Hochladen_steht_kein_Pflichtfeldfehler_an_der_Kategorie()
    {
        var klappliste = Render<MudBlazor.MudPopoverProvider>();
        var cut = Gerendert();
        cut.WaitForState(() => cut.FindAll("input[type=file]").Count == 1);

        cut.Find("input[name=kategorie]").Input("Noten");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();
        cut.WaitForState(() => cut.Find("input[name=kategorie]").GetAttribute("value") == "Noten");

        cut.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromText("Notenzeile", "probe.pdf", contentType: "application/pdf"));
        cut.WaitForState(() => cut.FindAll("button:not([disabled])").Any(b => b.TextContent.Contains("Hochladen")));
        cut.FindAll("button").First(b => b.TextContent.Contains("Hochladen")).Click();

        var snackbar = Services.GetRequiredService<ISnackbar>();
        cut.WaitForState(() => snackbar.ShownSnackbars.Any(m => m.Message?.ToString() == "Datei hochgeladen."));
        cut.WaitForState(() => string.IsNullOrEmpty(cut.Find("input[name=kategorie]").GetAttribute("value")));

        Assert.That(cut.Markup, Does.Not.Contain("Kategorie ist erforderlich"),
            "Erfolg und Fehler duerfen nicht nebeneinander stehen.");
    }

    /// Befund B9: `DateiLoeschenDialog.Loeschen` fing nur `ApiFehler`. Ein Verbindungsabbruch
    /// (HttpRequestException) lief damit aus dem Submit-Handler heraus; es gibt kein
    /// ErrorBoundary im Projekt, der Benutzer saehe das blazor-error-ui-Band ("Reload").
    /// Regel 2 des Briefs schreibt `catch (ApiFehler)` vor - an dieser einen Stelle ist sie
    /// eine Zeile zu eng, und `Dateiliste.Hochladen` macht es im selben Bauteil schon breiter.
    [Test]
    public void Ein_Netzwerkfehler_beim_Loeschen_reisst_die_Seite_nicht_um()
    {
        handler.Dateien = [Anhang()];
        handler.NetzfehlerBeimLoeschen = true;
        var cut = MitDialogen<Dateiliste>();

        cut.WaitForState(() => cut.Markup.Contains("probe.pdf"));
        cut.FindAll("div.fs-dateizeile button").Single(b => b.TextContent.Contains("Löschen")).Click();

        cut.WaitForState(() => cut.FindAll("form.fs-rueckfrage").Count == 1);
        cut.Find("form.fs-rueckfrage").Submit();

        // Der Wortlaut ist seit Teilplan 4c/Aufgabe 6 der allgemeine des `RueckfrageDialog`,
        // der `DateiLoeschenDialog` abgeloest hat - eine Rueckfrage fuer vier Faelle kann
        // keinen dateispezifischen Satz tragen. Was der Test zusichert, ist unveraendert:
        // Der Verbindungsabbruch wird gefangen, gemeldet, und der Dialog bleibt offen.
        cut.WaitForState(() => cut.Markup.Contains("Das hat nicht geklappt."));
        Assert.That(cut.FindAll("form.fs-rueckfrage"), Has.Count.EqualTo(1),
            "Der Dialog bleibt offen, damit die Rueckfrage nicht verloren geht.");
    }

    /// Befund B7: `$"{bytes / 1024.0:N1} kB"` formatiert mit der Umgebungskultur. In der
    /// laufenden Anwendung ist das harmlos (Program.cs setzt de-DE), im Test nicht - unter
    /// `LC_ALL=en_US.UTF-8` wurde `Fragt_die_Anhaenge_der_Entitaet_ab` rot ("2.0 kB" statt
    /// "2,0 kB"). `Common/Anzeige.cs` haelt fuer genau diesen Fall schon ein eigenes
    /// CultureInfo, mit derselben Begruendung.
    [Test]
    public void Die_Dateigroesse_bleibt_deutsch_auch_unter_fremder_Kultur()
    {
        var vorher = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("en-US");
            Assert.Multiple(() =>
            {
                Assert.That(Dateigroesse.Text(512), Is.EqualTo("512 B"));
                Assert.That(Dateigroesse.Text(2048), Is.EqualTo("2,0 kB"));
                Assert.That(Dateigroesse.Text(3 * 1024 * 1024), Is.EqualTo("3,0 MB"));
            });
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = vorher;
        }
    }

    /// Fixture-Regel: verschiedene Kategorien, verschiedene Arten. Ohne die zweite
    /// Kategorie waere der Filtertest in beide Richtungen gruen.
    private static DateianhangDto Medien(int id, string name, string mime, int kategorie) =>
        new(id, name, mime, 4096, "key", kategorie, 5,
            new DateTime(2026, 3, 2, 8, 0, 0, DateTimeKind.Utc), []);

    /// Eine `Dateiliste` mit eingeschaltetem Kategoriefilter, samt Popover- und
    /// Dialoganbieter - `MitDialogen<T>` kann keine Parameter setzen.
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> MitFilter() =>
        Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudDialogProvider>(1);
            builder.CloseComponent();
            builder.OpenComponent<Dateiliste>(2);
            builder.AddComponentParameter(3, nameof(Dateiliste.KategorieFilter), true);
            builder.CloseComponent();
        });

    [Test]
    public void Ein_PDF_bekommt_Anzeigen_eine_Audiodatei_Abspielen_und_eine_docx_keines_von_beiden()
    {
        var eigener = new ApiHandler
        {
            Dateien =
            [
                Medien(21, "Satzung.pdf", "application/pdf", 12),
                Medien(22, "Marsch.mp3", "audio/mpeg", 9),
                Medien(23, "Anschreiben.docx",
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document", 12),
                Medien(24, "logo.gif", "image/gif", 12),
                // Umbenannt und dabei die Endung verloren - der MIME-Typ traegt trotzdem.
                Medien(25, "Spielauftrag unterschrieben", "application/pdf", 12),
            ],
        };
        Services.AddSingleton(ApiMit(eigener));

        var cut = MitDialogen<Dateiliste>();
        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 5);

        var zeilen = cut.FindAll("div.fs-dateizeile");
        Assert.Multiple(() =>
        {
            Assert.That(zeilen[0].QuerySelectorAll("button.fs-anzeigen"), Has.Count.EqualTo(1));
            Assert.That(zeilen[0].QuerySelectorAll("button.fs-abspielen"), Is.Empty);
            Assert.That(zeilen[1].QuerySelectorAll("button.fs-abspielen"), Has.Count.EqualTo(1));
            Assert.That(zeilen[1].QuerySelectorAll("button.fs-anzeigen"), Is.Empty);
            // Abwesenheitszusicherung - die Sabotage dazu steht im Bericht.
            Assert.That(zeilen[2].QuerySelectorAll("button.fs-anzeigen"), Is.Empty);
            Assert.That(zeilen[2].QuerySelectorAll("button.fs-abspielen"), Is.Empty);
            // Herunterladen und Loeschen stehen ueberall.
            Assert.That(zeilen[2].TextContent, Does.Contain("Herunterladen").And.Contain("Löschen"));

            // Ein Bild gehoert zu "Anzeigen", nicht zu "Abspielen". Die Bedingung am Knopf
            // zaehlt die Arten EINZELN auf - `Bild` fiel dort anfangs durch und bekam
            // lautlos keinen Knopf, obwohl Erkennung und Vorschaufenster es schon konnten
            // (Nutzer am 2026-09-17: "bei logo.gif bekomme ich kein anzeigen button").
            Assert.That(zeilen[3].QuerySelectorAll("button.fs-anzeigen"), Has.Count.EqualTo(1));
            Assert.That(zeilen[3].QuerySelectorAll("button.fs-abspielen"), Is.Empty);

            // Ohne Endung im Namen entscheidet der MIME-Typ.
            Assert.That(zeilen[4].QuerySelectorAll("button.fs-anzeigen"), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Der_Klick_auf_ein_PDF_oeffnet_die_Vorschau_statt_herunterzuladen()
    {
        var eigener = new ApiHandler { Dateien = [Medien(21, "Satzung.pdf", "application/pdf", 12)] };
        Services.AddSingleton(ApiMit(eigener));
        var modul = JSInterop.SetupModule("./dateien.js");
        modul.Setup<string>("objektadresse", _ => true).SetResult("blob:http://x/9");
        modul.SetupVoid("gibFrei", _ => true).SetVoidResult();

        var cut = MitDialogen<Dateiliste>();
        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 1);

        cut.Find("div.fs-dateizeile button.fs-dateiname").Click();

        cut.WaitForState(() => cut.FindAll("iframe").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("iframe").GetAttribute("src"), Is.EqualTo("blob:http://x/9"));
            // `speichere` waere das alte Verhalten - es darf nicht mehr laufen.
            Assert.That(JSInterop.Invocations.Count(i => i.Identifier == "speichere"), Is.Zero);
        });
    }

    [Test]
    public void Der_Klick_auf_eine_sonstige_Datei_laedt_weiterhin_herunter()
    {
        var eigener = new ApiHandler
        {
            Dateien = [Medien(23, "Anschreiben.docx", "application/msword", 12)],
        };
        Services.AddSingleton(ApiMit(eigener));

        var cut = MitDialogen<Dateiliste>();
        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 1);

        cut.Find("div.fs-dateizeile button.fs-dateiname").Click();

        cut.WaitForState(() => JSInterop.Invocations.Any(i => i.Identifier == "speichere"));
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("iframe"), Is.Empty);
            Assert.That(eigener.Anfragen.Any(a => a.A == "/api/dateianhaenge/23/download"), Is.True);
        });
    }

    [Test]
    public void Ohne_KategorieFilter_gibt_es_kein_Filterfeld()
    {
        var eigener = new ApiHandler { Dateien = [Medien(21, "Satzung.pdf", "application/pdf", 12)] };
        Services.AddSingleton(ApiMit(eigener));

        var cut = MitDialogen<Dateiliste>();
        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 1);

        // Abwesenheitszusicherung - Sabotage im Bericht.
        Assert.That(cut.FindAll("input[name='kategoriefilter']"), Is.Empty);
    }

    [Test]
    public void Der_Kategoriefilter_blendet_die_uebrigen_Dateien_aus()
    {
        var eigener = new ApiHandler
        {
            Dateien =
            [
                Medien(21, "Satzung.pdf", "application/pdf", 12),
                Medien(22, "Marsch.mp3", "audio/mpeg", 9),
            ],
        };
        Services.AddSingleton(ApiMit(eigener));

        var cut = MitFilter();
        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 2);

        // `.Input(" ")`, nicht `.Change(…)`: Das Eingabefeld eines MudAutocomplete hat kein
        // onchange, und `.Input("")` oeffnet an einem nie beschriebenen Feld nichts
        // ("" -> "" ist keine Textaenderung). In 4d gemessen.
        cut.Find("input[name='kategoriefilter']").Input(" ");
        // **Im POPOVER suchen, nicht im ganzen Dokument.** Eine Dateizeile ist selbst ein
        // `div.mud-list-item` (MudListItem rendert ein div), und `FindAll` liefert in
        // Dokumentreihenfolge - die Zeile "Satzung.pdf" staende VOR dem
        // Klapplisteneintrag "Satzung". Ein `.First(… Contains("Satzung"))` klickte also
        // die Datei und oeffnete die Vorschau, statt zu filtern.
        cut.WaitForState(() => cut.FindAll("div.mud-popover div.mud-list-item").Count >= 2);
        cut.FindAll("div.mud-popover div.mud-list-item").First(e => e.TextContent.Contains("Satzung")).Click();

        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("div.fs-dateizeile").TextContent, Does.Contain("Satzung.pdf"));
            Assert.That(cut.Markup, Does.Not.Contain("Marsch.mp3"));
            // Der Server wurde NICHT erneut gefragt - gefiltert wird im Browser.
            Assert.That(eigener.Anfragen.Count(a => a.A.StartsWith("/api/dateianhaenge?")), Is.EqualTo(1));
        });
    }

    /// Die drei Knopftests unten schliessen Befund B3: Bis zur Modulpruefung war an diesen
    /// Knoepfen nur die ANWESENHEIT zugesichert. Die Sabotage "«Anzeigen»/«Abspielen» auf
    /// `Herunterladen` umverdrahtet" und "«Herunterladen» ohne `OnClick`" blieben beide
    /// gruen - sechs Knoepfe, die beliebig falsch haengen durften. Die Machart ist die der
    /// Abrechnung (`TerminAbrechnungTests.Die_Rechnung_bietet_Anzeigen_und_Herunterladen_an`):
    /// klicken, und zwar den Knopf DIESER Zeile, und die Wirkung an der Id festmachen.
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> DreiArten(out ApiHandler eigener)
    {
        eigener = new ApiHandler
        {
            Dateien =
            [
                Medien(21, "Satzung.pdf", "application/pdf", 12),
                Medien(22, "Marsch.mp3", "audio/mpeg", 9),
                Medien(23, "Anschreiben.docx",
                    "application/vnd.openxmlformats-officedocument.wordprocessingml.document", 12),
            ],
        };
        Services.AddSingleton(ApiMit(eigener));
        var modul = JSInterop.SetupModule("./dateien.js");
        modul.Setup<string>("objektadresse", _ => true).SetResult("blob:http://x/9");
        modul.SetupVoid("gibFrei", _ => true).SetVoidResult();
        modul.SetupVoid("speichere", _ => true).SetVoidResult();
        var cut = MitDialogen<Dateiliste>();
        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 3);
        return cut;
    }

    [Test]
    public void Der_Anzeigen_Knopf_oeffnet_die_Vorschau_des_PDF_dieser_Zeile()
    {
        var cut = DreiArten(out var eigener);

        cut.FindAll("div.fs-dateizeile")[0].QuerySelector("button.fs-anzeigen")!.Click();

        cut.WaitForState(() => cut.FindAll("iframe").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("iframe").GetAttribute("src"), Is.EqualTo("blob:http://x/9"));
            // Die Id der ERSTEN Zeile, nicht irgendeine - und nicht die 22 der Zeile daneben.
            Assert.That(eigener.Anfragen.Last(a => a.A.Contains("download")).A,
                Is.EqualTo("/api/dateianhaenge/21/download"));
            // Der Knopf zeigt AN, er laedt nicht herunter - genau die Sabotage aus B3.
            Assert.That(JSInterop.Invocations.Count(i => i.Identifier == "speichere"), Is.Zero);
        });
    }

    [Test]
    public void Der_Abspielen_Knopf_oeffnet_den_Abspieler_der_Tondatei_dieser_Zeile()
    {
        var cut = DreiArten(out var eigener);

        cut.FindAll("div.fs-dateizeile")[1].QuerySelector("button.fs-abspielen")!.Click();

        cut.WaitForState(() => cut.FindAll("audio").Count == 1);
        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("audio").GetAttribute("src"), Is.EqualTo("blob:http://x/9"));
            Assert.That(eigener.Anfragen.Last(a => a.A.Contains("download")).A,
                Is.EqualTo("/api/dateianhaenge/22/download"));
            Assert.That(cut.FindAll("iframe"), Is.Empty);
            Assert.That(JSInterop.Invocations.Count(i => i.Identifier == "speichere"), Is.Zero);
        });
    }

    /// Der dritte Knopf der Zeile - und die drei Argumente von `speichere`: Dateiname,
    /// Inhalt (base64 von [4, 5, 6] = "BAUG"), MIME-Typ. Ohne sie blieb
    /// `speichere("falsch.bin", [], "x/y")` unbemerkt (Sabotage 2, B4).
    [Test]
    public void Der_Herunterladen_Knopf_laedt_die_Datei_dieser_Zeile_herunter()
    {
        var cut = DreiArten(out var eigener);

        cut.FindAll("div.fs-dateizeile")[2].QuerySelectorAll("button")
            .First(b => b.TextContent.Contains("Herunterladen")).Click();

        cut.WaitForState(() => JSInterop.Invocations.Any(i => i.Identifier == "speichere"));
        var speichere = JSInterop.Invocations.Single(i => i.Identifier == "speichere");
        Assert.Multiple(() =>
        {
            Assert.That(eigener.Anfragen.Last(a => a.A.Contains("download")).A,
                Is.EqualTo("/api/dateianhaenge/23/download"));
            Assert.That(speichere.Arguments[0], Is.EqualTo("Anschreiben.docx"));
            Assert.That(speichere.Arguments[1], Is.EqualTo("BAUG"));
            Assert.That(speichere.Arguments[2],
                Is.EqualTo("application/vnd.openxmlformats-officedocument.wordprocessingml.document"));
            // Keine Vorschau - der Knopf laedt herunter, er zeigt nicht an.
            Assert.That(cut.FindAll("iframe"), Is.Empty);
        });
    }

    [Test]
    public void Ein_Filter_ohne_Treffer_sagt_es()
    {
        var eigener = new ApiHandler { Dateien = [Medien(22, "Marsch.mp3", "audio/mpeg", 9)] };
        Services.AddSingleton(ApiMit(eigener));

        var cut = MitFilter();
        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 1);

        cut.Find("input[name='kategoriefilter']").Input(" ");
        // Im Popover suchen - siehe den Test darueber.
        cut.WaitForState(() => cut.FindAll("div.mud-popover div.mud-list-item").Count >= 2);
        cut.FindAll("div.mud-popover div.mud-list-item").First(e => e.TextContent.Contains("Satzung")).Click();

        cut.WaitForState(() => cut.FindAll("div.fs-dateizeile").Count == 0);
        Assert.That(cut.Find(".fs-keine-treffer").TextContent,
            Does.Contain("Keine Dateien in dieser Kategorie."));
    }
}
