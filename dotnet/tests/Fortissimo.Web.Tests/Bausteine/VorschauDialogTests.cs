using System.Net;
using Bunit;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Web.Bausteine;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace Fortissimo.Web.Tests.Bausteine;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class VorschauDialogTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<string> Pfade { get; } = [];

        /// Gesetzt: Der Abruf haengt, bis der Test ihn freigibt - nur so laesst sich der
        /// ZWISCHENzustand (Ladeanzeige) ueberhaupt beobachten. Ein sofort antwortender
        /// Handler macht ihn unsichtbar, und der Test waere in beide Richtungen gruen
        /// (Regel 6 der Testbasis, in 4c zweimal teuer gelernt).
        public TaskCompletionSource? Bremse { get; set; }

        public bool Werfen { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            Pfade.Add(a.RequestUri!.PathAndQuery);
            if (Bremse is { } b) await b.Task;
            if (Werfen) throw new HttpRequestException("Verbindung fehlgeschlagen");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([7, 8, 9]) };
        }
    }

    /// Fixture-Regel: Id 4711 (nicht 1), Name mit Umlaut und Leerzeichen, MimeType kein
    /// Standardwert. Die Id wandert in den Pfad - eine 1 waere von einem hartcodierten
    /// Pfad nicht zu unterscheiden (Regel 9, Befund B2 der Modulpruefung Terminseite).
    private static DateianhangDto Anhang(string name = "Ablaufplan Umzug.pdf", string mime = "application/pdf") =>
        new(4711, name, mime, 2048, "key", 9, 5,
            new DateTime(2026, 2, 1, 9, 0, 0, DateTimeKind.Utc),
            [new VerknuepfungZeileDto(4712, "Kunde", 33)]);

    private (IRenderedComponent<Bunit.Rendering.ContainerFragment> Cut, ApiHandler Handler) Oeffne(
        DateianhangDto anhang, bool bremsen = false, bool werfen = false)
    {
        var handler = new ApiHandler { Werfen = werfen };
        if (bremsen) handler.Bremse = new TaskCompletionSource();
        Services.AddSingleton(ApiMit(handler));

        var modul = JSInterop.SetupModule("./dateien.js");
        modul.Setup<string>("objektadresse", _ => true).SetResult("blob:http://x/1");
        modul.SetupVoid("gibFrei", _ => true).SetVoidResult();

        var cut = Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudDialogProvider>(1);
            builder.CloseComponent();
        });
        var dienst = Services.GetRequiredService<IDialogService>();
        cut.InvokeAsync(() => dienst.ZeigeVorschau(anhang)).Wait();
        return (cut, handler);
    }

    /// Wartet auf etwas, das NEBEN dem Renderbaum passiert - hier die Freigabe einer
    /// Objektadresse, nachdem der Dialog schon verworfen ist. `WaitForState` taugt dafuer
    /// nicht: Es prueft seine Bedingung nur, wenn eine Komponente rendert.
    private static void WarteAuf(Func<bool> bedingung, string meldung)
    {
        var ende = DateTime.UtcNow.AddSeconds(5);
        while (!bedingung() && DateTime.UtcNow < ende) Thread.Sleep(10);
        Assert.That(bedingung(), Is.True, meldung);
    }

    [Test]
    public void Ein_PDF_steht_im_iframe_und_traegt_die_Blob_Adresse()
    {
        var (cut, handler) = Oeffne(Anhang());

        cut.WaitForState(() => cut.FindAll("iframe").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("iframe").GetAttribute("src"), Is.EqualTo("blob:http://x/1"));
            Assert.That(cut.Find("iframe").GetAttribute("title"), Is.EqualTo("Ablaufplan Umzug.pdf"));
            // Pfadzusicherung (Regel 9): 4711, nicht irgendeine Id.
            Assert.That(handler.Pfade, Is.EqualTo(new[] { "/api/dateianhaenge/4711/download" }));
            Assert.That(cut.FindAll("audio"), Is.Empty);
            Assert.That(cut.FindAll("video"), Is.Empty);
        });
    }

    [TestCase("Marsch.mp3", "audio/mpeg", "audio", TestName = "Eine Audiodatei kommt in den Abspieler")]
    [TestCase("Umzug 2026.mp4", "video/mp4", "video", TestName = "Eine Videodatei kommt in den Abspieler")]
    public void Medien_stehen_im_eingebauten_Abspieler(string name, string mime, string element)
    {
        var (cut, _) = Oeffne(Anhang(name, mime));

        cut.WaitForState(() => cut.FindAll(element).Count == 1);

        var knoten = cut.Find(element);
        Assert.Multiple(() =>
        {
            Assert.That(knoten.GetAttribute("src"), Is.EqualTo("blob:http://x/1"));
            // `controls` ist ein HTML-Boolean-Attribut: Blazor rendert es als leeren Wert.
            // Ein Vergleich auf "true" waere immer rot (dieselbe Falle wie aria-pressed,
            // nur andersherum) - deshalb HasAttribute.
            Assert.That(knoten.HasAttribute("controls"), Is.True);
            Assert.That(cut.FindAll("iframe"), Is.Empty);
        });
    }

    [Test]
    public void Der_MimeTyp_geht_in_die_Objektadresse()
    {
        var (cut, _) = Oeffne(Anhang("Marsch.mp3", "audio/mpeg"));
        cut.WaitForState(() => cut.FindAll("audio").Count == 1);

        var aufruf = JSInterop.Invocations.Single(i => i.Identifier == "objektadresse");
        Assert.Multiple(() =>
        {
            // ERSTES Argument sind die Bytes, base64-kodiert: der Handler liefert
            // [7, 8, 9], das ist "BwgJ". Ohne diese Zeile blieb der Test gruen, wenn der
            // Dialog `Objektadresse([], MimeTyp)` rief - die Vorschau bekaeme einen LEEREN
            // Blob und zeigte ein leeres Blatt (Sabotage 1 der Modulpruefung, B4).
            Assert.That(aufruf.Arguments[0], Is.EqualTo("BwgJ"));
            // Zweites Argument ist der MIME-Typ - ohne ihn stellte der Browser die Datei
            // nicht dar, sondern boete sie zum Speichern an.
            Assert.That(aufruf.Arguments[1], Is.EqualTo("audio/mpeg"));
        });
    }

    [Test]
    public void Waehrend_des_Ladens_steht_eine_Ladeanzeige()
    {
        var (cut, handler) = Oeffne(Anhang(), bremsen: true);

        // Kein WaitFor…: Der Zustand ist JETZT da und verschwindet, sobald die Bremse faellt.
        Assert.Multiple(() =>
        {
            Assert.That(cut.FindAll("div[role='status']"), Has.Count.EqualTo(1));
            Assert.That(cut.FindAll("iframe"), Is.Empty);
            // Der Herunterladen-Knopf ist gesperrt, solange nichts da ist.
            Assert.That(cut.FindAll("button").First(b => b.TextContent.Contains("Herunterladen"))
                .HasAttribute("disabled"), Is.True);
        });

        handler.Bremse!.SetResult();
        cut.WaitForState(() => cut.FindAll("iframe").Count == 1);
        Assert.That(cut.FindAll("div[role='status']"), Is.Empty);
    }

    [Test]
    public void Ein_Fehler_beim_Laden_steht_als_Meldung_im_Dialog()
    {
        var (cut, _) = Oeffne(Anhang(), werfen: true);

        cut.WaitForState(() => cut.FindAll("div[role='alert']").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("div[role='alert']").TextContent,
                Does.Contain("Die Datei konnte nicht geladen werden."));
            Assert.That(cut.FindAll("iframe"), Is.Empty);
            // Der Dialog bleibt offen und schliessbar - er ersetzt sich nicht selbst
            // durch eine Fehlermeldung ohne Ausweg.
            Assert.That(cut.FindAll("button").Any(b => b.TextContent.Contains("Schließen")), Is.True);
        });
    }

    [Test]
    public void Beim_Schliessen_wird_die_Objektadresse_freigegeben()
    {
        var (cut, _) = Oeffne(Anhang());
        cut.WaitForState(() => cut.FindAll("iframe").Count == 1);
        Assert.That(JSInterop.Invocations.Count(i => i.Identifier == "gibFrei"), Is.Zero,
            "Vor dem Schliessen darf nichts freigegeben sein - sonst waere das Bild leer.");

        // Nur der zweite Selektor traegt: Beide Knoepfe des Dialogs sind Textknoepfe
        // (`Variant` nicht gesetzt), `mud-button-filled` trifft nichts. Ein Selektor mit
        // einem toten ersten Zweig ist irrefuehrend.
        cut.Find("div.mud-dialog-actions button:last-child").Click();
        cut.WaitForState(() => cut.FindAll("iframe").Count == 0);

        // MudBlazor verwirft die Dialogkomponente beim Schliessen, DisposeAsync laeuft,
        // gibFrei genau einmal - auch bei Escape und Klick auf den Hintergrund, die ein
        // eigener Rueckruf am Schliessen-Knopf uebersehen haette.
        cut.WaitForState(() => JSInterop.Invocations.Count(i => i.Identifier == "gibFrei") == 1);
        Assert.That(JSInterop.Invocations.Single(i => i.Identifier == "gibFrei").Arguments[0],
            Is.EqualTo("blob:http://x/1"));
    }

    [Test]
    public void Der_Herunterladen_Knopf_holt_den_Inhalt_und_reicht_ihn_weiter()
    {
        var (cut, handler) = Oeffne(Anhang());
        cut.WaitForState(() => cut.FindAll("iframe").Count == 1);

        cut.FindAll("div.mud-dialog-actions button").First(b => b.TextContent.Contains("Herunterladen")).Click();

        cut.WaitForState(() => handler.Pfade.Count == 2);
        var speichere = JSInterop.Invocations.Single(i => i.Identifier == "speichere");
        Assert.Multiple(() =>
        {
            Assert.That(handler.Pfade[1], Is.EqualTo("/api/dateianhaenge/4711/download"));
            // Alle DREI Argumente, nicht nur die Anwesenheit des Aufrufs: Gegen
            // `speichere("falsch.bin", [], "x/y")` blieb dieser Test gruen, und die Datei
            // laege unter falschem Namen, leer und mit falschem Typ auf der Platte
            // (Sabotage 2 der Modulpruefung, B4).
            Assert.That(speichere.Arguments[0], Is.EqualTo("Ablaufplan Umzug.pdf"));
            // [7, 8, 9] base64-kodiert.
            Assert.That(speichere.Arguments[1], Is.EqualTo("BwgJ"));
            Assert.That(speichere.Arguments[2], Is.EqualTo("application/pdf"));
        });
    }

    /// Befund B1: Wer eine grosse Datei oeffnet und nicht abwartet, verlor die Objektadresse.
    /// `DisposeAsync` steigt bei `adresse is null` aus - und genau das ist der Stand,
    /// solange der Abruf laeuft; der Fortsetzungsteil legte die Adresse DANACH an, in ein
    /// Feld, das niemand mehr liest. Gemessen wurde `objektadresse=1 gibFrei=0`; der Blob
    /// blieb bis zum Neuladen der Seite im Speicher des Browsers (bei einem Video aus dem
    /// Notenarchiv leicht hundert Megabyte).
    ///
    /// Der Handler MUSS gebremst sein: Ohne Bremse ist das Laden vor dem Klick fertig, und
    /// der Test pruefte denselben Ablauf wie `Beim_Schliessen…` (Regel 2 der Testbasis).
    [Test]
    public void Schliessen_waehrend_des_Ladens_gibt_die_Objektadresse_trotzdem_frei()
    {
        var (cut, handler) = Oeffne(Anhang(), bremsen: true);

        // Noch haengt der Abruf - es gibt keine Adresse, die DisposeAsync sehen koennte.
        Assert.That(JSInterop.Invocations.Count(i => i.Identifier == "objektadresse"), Is.Zero);
        cut.Find("div.mud-dialog-actions button:last-child").Click();
        cut.WaitForState(() => cut.FindAll("div.mud-dialog").Count == 0);

        // Erst JETZT kommt die Datei an: Der Abruf laeuft weiter, der Dialog ist schon weg.
        handler.Bremse!.SetResult();

        // NICHT `WaitForState`: Das prueft seine Bedingung nur bei einem Rendervorgang, und
        // hier rendert nichts mehr - der Dialog ist weg, die Aufraeumarbeit laeuft neben dem
        // Renderbaum (gemessen: "Check count: 1", der Test lief in die Zeitgrenze, obwohl
        // die Freigabe erfolgte). Deshalb eine eigene Warteschleife.
        WarteAuf(() => JSInterop.Invocations.Count(i => i.Identifier == "gibFrei") == 1,
            "Die Objektadresse wurde nach dem Schliessen nicht freigegeben.");
        Assert.Multiple(() =>
        {
            // Die Adresse ist entstanden - und wieder zurueckgegeben, genau einmal.
            Assert.That(JSInterop.Invocations.Count(i => i.Identifier == "objektadresse"), Is.EqualTo(1));
            Assert.That(JSInterop.Invocations.Single(i => i.Identifier == "gibFrei").Arguments[0],
                Is.EqualTo("blob:http://x/1"));
        });
    }

    /// Ein Bild wird im Fenster angezeigt, nicht bloss zum Herunterladen angeboten - der
    /// Browser kann es von sich aus. Die Vorschau kannte anfangs nur PDF, Ton und Video;
    /// `logo.gif` bekam deshalb keinen Anzeigen-Knopf (Nutzer am 2026-09-17).
    ///
    /// `<img>` und NICHT `<object>`/`<iframe>`: Eine SVG-Datei kann Skripte enthalten, die
    /// der Browser im `<img>` nicht ausfuehrt. Der Test haelt das Element deshalb fest.
    [Test]
    public void Ein_Bild_wird_als_img_angezeigt()
    {
        var (cut, _) = Oeffne(Anhang("logo.gif", "image/gif"));

        cut.WaitForState(() => cut.FindAll("img.fs-vorschau-bild").Count == 1);

        var bild = cut.Find("img.fs-vorschau-bild");
        Assert.Multiple(() =>
        {
            Assert.That(bild.GetAttribute("src"), Does.StartWith("blob:"));
            // Ein leeres `alt` liesse ein Vorleseprogramm das Bild ueberspringen.
            Assert.That(bild.GetAttribute("alt"), Is.EqualTo("logo.gif"));
            Assert.That(cut.FindAll("p.fs-vorschau-sonstige"), Is.Empty,
                "ein Bild ist keine sonstige Datei");
            Assert.That(cut.FindAll("iframe"), Is.Empty);
        });
    }

    /// Befund B8: Der `switch` hatte `Pdf`, `Audio` und `default` - `Dateiart.Sonstige`
    /// landete damit im VIDEOzweig, und eine .docx bekam ein leeres `<video>` (gemessen:
    /// video=1 iframe=0 audio=0). Ueber die vier Aufrufstellen ist der Fall nicht
    /// erreichbar, `ZeigeVorschau` ist aber eine oeffentliche Erweiterungsmethode ohne
    /// Waechter - die naechste Aufrufstelle liefe stumm hinein.
    [Test]
    public void Eine_sonstige_Datei_bekommt_einen_Satz_statt_eines_leeren_Abspielers()
    {
        var (cut, _) = Oeffne(Anhang("Anschreiben.docx",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document"));

        cut.WaitForState(() => cut.FindAll("p.fs-vorschau-sonstige").Count == 1);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("p.fs-vorschau-sonstige").TextContent,
                Does.Contain("lässt sich hier nicht anzeigen"));
            Assert.That(cut.FindAll("video"), Is.Empty);
            Assert.That(cut.FindAll("iframe"), Is.Empty);
            Assert.That(cut.FindAll("audio"), Is.Empty);
        });
    }

    /// Befund B10: Schlug das Laden fehl, blieb `adresse` null und der Knopf grau - wer an
    /// einem Aussetzer hing, konnte keinen zweiten Versuch machen. Die Vorlage laesst ihn
    /// stehen (`PdfFenster.tsx:105-121`), und `Herunterladen()` holt ohnehin einen FRISCHEN
    /// Abruf, nicht die Blob-Adresse. Waehrend des Ladens bleibt die Sperre richtig - das
    /// sichert `Waehrend_des_Ladens_steht_eine_Ladeanzeige` weiter zu.
    [Test]
    public void Nach_einem_Ladefehler_bleibt_Herunterladen_benutzbar()
    {
        var handler = new ApiHandler { Werfen = true };
        Services.AddSingleton(ApiMit(handler));
        var modul = JSInterop.SetupModule("./dateien.js");
        modul.Setup<string>("objektadresse", _ => true).SetResult("blob:http://x/1");
        modul.SetupVoid("gibFrei", _ => true).SetVoidResult();
        var cut = Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudDialogProvider>(1);
            builder.CloseComponent();
        });
        var dienst = Services.GetRequiredService<IDialogService>();
        cut.InvokeAsync(() => dienst.ZeigeVorschau(Anhang())).Wait();
        cut.WaitForState(() => cut.FindAll("div[role='alert']").Count == 1);

        var knopf = cut.FindAll("div.mud-dialog-actions button").First(b => b.TextContent.Contains("Herunterladen"));
        Assert.That(knopf.HasAttribute("disabled"), Is.False, "Der zweite Versuch muss moeglich sein.");

        // Und er tut auch wirklich etwas: Der zweite Abruf geht hinaus.
        handler.Werfen = false;
        knopf.Click();
        cut.WaitForState(() => JSInterop.Invocations.Any(i => i.Identifier == "speichere"));
        Assert.That(handler.Pfade.Last(), Is.EqualTo("/api/dateianhaenge/4711/download"));
    }

    // --- Erzeugtes PDF anhängen (v3.1.14) ---------------------------------------------
    //
    // Wunsch des Nutzers vom 2026-09-16: „dass gerade erzeugte PDF an den aktuellen
    // datensatz anzuhängen". Angehängt wird genau das PDF, das in der Vorschau steht -
    // kein zweites, neu erzeugtes, das inzwischen abweichen könnte.

    /// Antwortet auf die Kategorieabfrage mit den Stammdaten und nimmt den Upload entgegen.
    private sealed class AnhaengeHandler : HttpMessageHandler
    {
        public List<(string Pfad, string Rumpf)> Anfragen { get; } = [];
        public bool OhneDokumentKategorie { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage a, CancellationToken ct)
        {
            var pfad = a.RequestUri!.PathAndQuery;
            Anfragen.Add((pfad, a.Content is null ? "" : await a.Content.ReadAsStringAsync(ct)));

            if (pfad.Contains("stammdaten/dateikategorien"))
            {
                var werte = OhneDokumentKategorie
                    ? """[{"id":9,"kategorieId":4,"wert":"Noten","sortierung":1,"aktiv":true}]"""
                    : """[{"id":7,"kategorieId":4,"wert":"Dokument","sortierung":1,"aktiv":true}]""";
                return new HttpResponseMessage(HttpStatusCode.OK)
                { Content = new StringContent(werte, System.Text.Encoding.UTF8, "application/json") };
            }

            if (pfad.EndsWith("dateianhaenge"))
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent(
                        """{"id":99,"dateiname":"Zusagen.pdf","mimeType":"application/pdf","groesseBytes":4,"storageKey":"k","kategorieId":7,"hochgeladenVonUserId":1,"hochgeladenAm":"2026-09-16T10:00:00Z","verknuepfungen":[]}""",
                        System.Text.Encoding.UTF8, "application/json"),
                };

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([7, 8, 9]) };
        }
    }

    private (IRenderedComponent<Bunit.Rendering.ContainerFragment> Cut, AnhaengeHandler Handler) OeffnePdf(Druckziel? ziel)
    {
        var handler = new AnhaengeHandler();
        Services.AddSingleton(ApiMit(handler));
        var modul = JSInterop.SetupModule("./dateien.js");
        modul.Setup<string>("objektadresse", _ => true).SetResult("blob:http://x/1");
        modul.SetupVoid("gibFrei", _ => true).SetVoidResult();
        modul.SetupVoid("speichere", _ => true).SetVoidResult();

        var cut = Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudDialogProvider>(1);
            builder.CloseComponent();
        });
        var dienst = Services.GetRequiredService<IDialogService>();
        cut.InvokeAsync(() => dienst.ZeigePdfVorschau("Zusagen.pdf", [37, 80, 68, 70], ziel)).Wait();
        return (cut, handler);
    }

    /// Ohne Zieldatensatz gibt es den Knopf nicht - aus einer Mitgliederliste heraus gibt
    /// es keinen einen Datensatz, an den die Liste gehörte.
    [Test]
    public void Ohne_Ziel_fehlt_der_Anhaengen_Knopf()
    {
        var (cut, _) = OeffnePdf(ziel: null);

        cut.WaitForState(() => cut.FindAll("iframe").Count == 1);
        Assert.That(cut.FindAll("[name=anhaengen]"), Is.Empty);
    }

    /// **Der Kern:** Mit Ziel wird genau der gezeigte Inhalt am Datensatz abgelegt.
    ///
    /// SABOTAGE: In `VorschauDialog.Anhaengen` den Upload weglassen - dann steht keine
    /// Anfrage auf `dateianhaenge` in der Aufzeichnung.
    [Test]
    public async Task Mit_Ziel_wird_das_gezeigte_PDF_angehaengt()
    {
        var (cut, handler) = OeffnePdf(new Druckziel("Termin", 42, "diesen Termin"));
        cut.WaitForState(() => cut.FindAll("[name=anhaengen]").Count == 1);

        await cut.Find("[name=anhaengen]").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.That(
            handler.Anfragen.Any(x => x.Pfad.EndsWith("dateianhaenge")), Is.True));
        var hochgeladen = handler.Anfragen.Last(x => x.Pfad.EndsWith("dateianhaenge")).Rumpf;
        Assert.Multiple(() =>
        {
            Assert.That(hochgeladen, Does.Contain("Termin"), "der Entitätstyp muss mitgehen");
            Assert.That(hochgeladen, Does.Contain("42"), "und die Id des Datensatzes");
            Assert.That(hochgeladen, Does.Contain("%PDF"), "und zwar der gezeigte Inhalt");
        });
    }

    /// Ein zweiter Klick legte dieselbe Datei ein zweites Mal ab.
    [Test]
    public async Task Nach_dem_Anhaengen_ist_der_Knopf_gesperrt()
    {
        var (cut, _) = OeffnePdf(new Druckziel("Termin", 42, "diesen Termin"));
        cut.WaitForState(() => cut.FindAll("[name=anhaengen]").Count == 1);

        await cut.Find("[name=anhaengen]").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.That(
            cut.Find("[name=anhaengen]").HasAttribute("disabled"), Is.True));
        Assert.That(cut.Find("[name=anhaengen]").TextContent, Does.Contain("Angehängt"));
    }

    /// Fehlt die Kategorie „Dokument", wird NICHT irgendeine andere genommen - das Blatt
    /// läge sonst unter „Noten" und wäre dort nicht wiederzufinden.
    [Test]
    public async Task Ohne_die_Kategorie_Dokument_wird_nichts_abgelegt()
    {
        var handler = new AnhaengeHandler { OhneDokumentKategorie = true };
        Services.AddSingleton(ApiMit(handler));
        var modul = JSInterop.SetupModule("./dateien.js");
        modul.Setup<string>("objektadresse", _ => true).SetResult("blob:http://x/1");
        modul.SetupVoid("gibFrei", _ => true).SetVoidResult();

        var cut = Render(builder =>
        {
            builder.OpenComponent<MudPopoverProvider>(0);
            builder.CloseComponent();
            builder.OpenComponent<MudDialogProvider>(1);
            builder.CloseComponent();
        });
        var dienst = Services.GetRequiredService<IDialogService>();
        await cut.InvokeAsync(() => dienst.ZeigePdfVorschau("Zusagen.pdf", [37, 80, 68, 70],
            new Druckziel("Termin", 42, "diesen Termin")));
        cut.WaitForState(() => cut.FindAll("[name=anhaengen]").Count == 1);

        await cut.Find("[name=anhaengen]").ClickAsync(new());

        cut.WaitForAssertion(() => Assert.That(
            handler.Anfragen.Any(x => x.Pfad.Contains("dateikategorien")), Is.True));
        Assert.That(handler.Anfragen.Any(x => x.Pfad.EndsWith("dateianhaenge")), Is.False,
            "lieber gar nicht ablegen als an der falschen Stelle");
    }

}
