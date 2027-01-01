using Microsoft.AspNetCore.Components;
using MudBlazor;
using Fortissimo.Web.Bausteine;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Users;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class BenutzerTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<BenutzerDto> Konten { get; set; } = [];
        public List<MitgliedDto> Mitglieder { get; set; } = [];
        public List<(HttpMethod Verfahren, string Adresse, string Rumpf)> Anfragen { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            var pfad = anfrage.RequestUri!.AbsolutePath;
            Anfragen.Add((anfrage.Method, anfrage.RequestUri.PathAndQuery, rumpf));

            if (pfad.EndsWith("mitglieder"))
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(Mitglieder, options: JsonVertrag.Optionen),
                };

            if (anfrage.Method != HttpMethod.Get)
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(Konten.FirstOrDefault() ?? Konto(), options: JsonVertrag.Optionen),
                };

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(Konten, options: JsonVertrag.Optionen),
            };
        }
    }

    private static BenutzerDto Konto(int id = 1, string email = "lina@verein.de", Role rolle = Role.MITGLIED,
        bool aktiv = true, MitgliedKurzDto? mitglied = null) =>
        new(id, email, rolle, aktiv, false, 3, new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc), mitglied);

    private static MitgliedDto Mitglied(int id, string vorname, string nachname, string? email = null,
        DateTime? austritt = null) =>
        new(id, null, null, vorname, nachname, null, null, null, null, null, null, email, 1, null, austritt, null,
            null, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), true, true, null, null, null, false, [], []);

    private ApiHandler handler = null!;


    /// **Seit dem 2026-09-15 ist das Formular eine Seite, kein Dialog.** Die Tests rendern
    /// die Formularkomponente deshalb unmittelbar statt sie ueber die Liste zu oeffnen.
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Formular(BenutzerDto? konto)
    {
        return Render(b =>
        {
            b.OpenComponent<MudPopoverProvider>(0);
            b.CloseComponent();
            b.OpenComponent<MudDialogProvider>(1);
            b.CloseComponent();
            b.OpenComponent<BenutzerFormular>(2);
            b.AddAttribute(3, "Konto", konto);
            b.AddAttribute(4, "Mitglieder", (IReadOnlyList<Auswahleintrag>)handler.Mitglieder.Select(m => new Auswahleintrag(m.Id, $"{m.Vorname} {m.Nachname}")).ToList());
            // Wie BenutzerNeu es durchreicht: die Adresse aus dem Mitgliederbestand.
            b.AddAttribute(5, "EMailZumMitglied", (Func<int, string?>)(id =>
                handler.Mitglieder.FirstOrDefault(m => m.Id == id)?.Email));
            b.CloseComponent();
        });
    }

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler { Mitglieder = [Mitglied(11, "Lina", "Ahrens")] };
        Services.AddSingleton(ApiMit(handler));
    }

    /// Die Rolle steht deutsch in der Liste, nicht als Enum-Name - "VERWALTUNG" waere kein
    /// Wort, das in einer deutschen Oberflaeche stehen darf.
    [Test]
    public void Zeigt_die_Rolle_auf_Deutsch()
    {
        handler.Konten = [Konto(rolle: Role.VERWALTUNG, mitglied: new(11, "Lina", "Ahrens"))];

        var cut = MitDialogen<Benutzer>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        var zeile = cut.Find("tbody tr").TextContent;
        Assert.That(zeile, Does.Contain("Verwaltung"));
        Assert.That(zeile, Does.Not.Contain("VERWALTUNG"));
        Assert.That(zeile, Does.Contain("Lina Ahrens"));
    }

    [Test]
    public void Ohne_verknuepftes_Mitglied_steht_ein_Strich()
    {
        handler.Konten = [Konto()];

        var cut = MitDialogen<Benutzer>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.That(cut.FindAll("tbody tr td")[2].TextContent.Trim(), Is.EqualTo("–"));
    }

    /// Beim Anlegen braucht es ein Passwort, beim Aendern nicht - dasselbe Formular, zwei
    /// Gesichter. Ein Passwortfeld im Bearbeiten-Fall waere eine Aufforderung, das Passwort
    /// eines anderen zu ueberschreiben, ohne es zu wollen.
    [Test]
    public void Das_Passwortfeld_gibt_es_nur_beim_Anlegen()
    {
        handler.Konten = [Konto()];

        var cut = Formular(handler.Konten.First());

        Assert.That(cut.FindAll("input[name=passwort]"), Is.Empty);
        Assert.That(cut.FindAll("input[name=neues-passwort]"), Has.Count.EqualTo(1),
            "Beim Bearbeiten steht stattdessen das Zuruecksetzen zur Verfuegung.");
    }

    [Test]
    public void Beim_Anlegen_steht_das_Passwortfeld_und_kein_Zuruecksetzen()
    {
        var cut = Formular(null);
        OhneEinladung(cut);

        Assert.That(cut.FindAll("input[name=passwort]"), Has.Count.EqualTo(1));
        Assert.That(cut.FindAll("input[name=neues-passwort]"), Is.Empty);
    }

    /// Die Rolle ist im DTO Pflicht und nullbar (CreateUserDto.Role), damit ein fehlendes
    /// Feld nicht stillschweigend zu ADMINISTRATOR wird. Die Oberflaeche schickt deshalb
    /// immer eine - und vorbelegt ist die engste, nicht die weitreichendste.
    [Test]
    public void Ein_neues_Konto_ist_vorbelegt_mit_der_Rolle_Mitglied()
    {
        var cut = Formular(null);
        OhneEinladung(cut);

        cut.Find("input[name=email]").Change("neu@verein.de");
        cut.Find("input[name=passwort]").Change("abcd-efgh-ijkl-mnop");
        cut.Find("form.fs-benutzer").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Post), Is.True));
        var post = handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Post);
        Assert.That(post.Adresse, Is.EqualTo("/api/users"));
        Assert.That(post.Rumpf, Does.Contain("\"role\":\"MITGLIED\""));
    }

    /// Ein zu kurzes Passwort faellt hier auf, nicht erst im 400 des Servers.
    [Test]
    public void Ein_zu_kurzes_Passwort_wird_nicht_abgeschickt()
    {
        var cut = Formular(null);
        OhneEinladung(cut);

        cut.Find("input[name=email]").Change("neu@verein.de");
        cut.Find("input[name=passwort]").Change("kurz");
        cut.Find("form.fs-benutzer").Submit();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("mindestens 12 Zeichen")));
        Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Post), Is.False);
    }

    [Test]
    public void Speichern_schickt_nur_das_geaenderte_Feld()
    {
        // Bewusst von den Dialog-Vorbelegungen (MITGLIED, aktiv, kein Mitglied) weg gedreht:
        // Sonst waere "role"/"aktiv" auch dann nicht im Rumpf, wenn OnInitialized die Werte
        // aus dem Konto gar nicht erst uebernaehme - die Zusicherungen unten bewiesen dann
        // nur die Vorbelegung, nicht den Feld-Diff (Abschlusspruefung 4b, WICHTIG 1).
        handler.Konten = [Konto(rolle: Role.ADMINISTRATOR, aktiv: false, mitglied: new(11, "Lina", "Ahrens"))];

        var cut = Formular(handler.Konten.First());

        cut.Find("input[name=email]").Change("lina.ahrens@verein.de");
        cut.Find("form.fs-benutzer").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Patch), Is.True));
        var patch = handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Patch);
        Assert.That(patch.Adresse, Is.EqualTo("/api/users/1"));
        Assert.That(patch.Rumpf, Does.Contain("\"email\":\"lina.ahrens@verein.de\""));
        Assert.That(patch.Rumpf, Does.Not.Contain("\"role\""), "Die unveraenderte Rolle darf nicht mitgehen.");
        Assert.That(patch.Rumpf, Does.Not.Contain("\"aktiv\""), "Der unveraenderte Schalter darf nicht mitgehen.");
        Assert.That(patch.Rumpf, Does.Not.Contain("mitgliedId"), "Die unveraenderte Mitglied-Verknuepfung darf nicht mitgehen.");
    }

    /// Das Zuruecksetzen geht ueber einen eigenen Endpunkt und **nicht** ueber das Absenden
    /// des Formulars - der Knopf darf das Konto nicht nebenbei mitspeichern.
    [Test]
    public void Passwort_setzen_geht_an_den_eigenen_Endpunkt()
    {
        handler.Konten = [Konto()];

        var cut = Formular(handler.Konten.First());

        cut.Find("input[name=neues-passwort]").Change("abcd-efgh-ijkl-mnop");
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Passwort setzen").Click();

        cut.WaitForAssertion(() => Assert.That(
            handler.Anfragen.Any(a => a.Adresse == "/api/users/1/passwort"), Is.True));
        Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Patch), Is.False,
            "Das Zuruecksetzen darf das Konto nicht nebenbei mitspeichern.");
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = MitDialogen<Benutzer>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden.")));
    }

    /// Befund B2 der Nachpruefung von 4c, hier als Bestandsproblem seit 4b: Der Stern am
    /// Pflichtfeld versprach eine Pruefung, die es nicht gab. Jetzt sperrt das leere Feld
    /// den Knopf - die Regel selbst steht in `FormularDialog`/`Pflichtfeld`.
    [Test]
    public void Ohne_Mailadresse_oder_Passwort_bleibt_das_Speichern_gesperrt()
    {
        var cut = Formular(null);
        OhneEinladung(cut);

        Assert.That(cut.Find("form.fs-benutzer button[type=submit]").HasAttribute("disabled"), Is.True,
            "Das leere Pflichtfeld sperrt das Speichern.");

        // Ohne Einladungsmail sind BEIDE Pflicht - erst die Mailadresse allein gibt den
        // Knopf noch nicht frei, und genau das unterscheidet diesen Test von einer blossen
        // Gegenprobe. (Mit Einladung entfaellt das Passwortfeld, siehe die Tests unten.)
        cut.Find("input[name=email]").Change("neu@example.org");
        Assert.That(cut.Find("form.fs-benutzer button[type=submit]").HasAttribute("disabled"), Is.True,
            "Ohne Passwort bleibt der Knopf gesperrt.");

        cut.Find("input[name=passwort]").Change("abcd-efgh-ijkl-mnop");

        cut.WaitForState(() => !cut.Find("form.fs-benutzer button[type=submit]").HasAttribute("disabled"));
        Assert.Pass();
    }

    /// Punkt (d) aus 4b, zweiter Nutzer: Die Vorlage gibt dem Mitglieds-Auswahlfeld ein
    /// `zielHref` (benutzer/page.tsx:203). Hier steht die Verdrahtung - dass `Auswahlfeld`
    /// den Knopf ueberhaupt kann, pruefen die AuswahlfeldTests.
    [Test]
    public void Das_Mitgliedsfeld_traegt_einen_Sprungknopf_zum_Mitglied()
    {
        handler.Konten = [Konto(mitglied: new(11, "Lina", "Ahrens"))];

        var cut = Formular(handler.Konten.First());

        var knopf = cut.Find("form.fs-benutzer a[aria-label='Lina Ahrens in neuem Tab öffnen']");
        Assert.That(knopf.GetAttribute("href"), Is.EqualTo("/mitglieder/11/bearbeiten"));
    }

    // --- Zugangsdaten per E-Mail (v3.1.13) ------------------------------------------

    /// Nimmt dem Formular den vorbelegten Haken ab - der Zustand, den die Tests oben
    /// beschreiben: Passwort von Hand vergeben und persönlich weitergeben.
    private static void OhneEinladung(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut) =>
        cut.Find("input[name=einladung-senden]").Change(false);

    /// **Vorbelegt mit „ja"** (Entscheidung des Nutzers vom 2026-09-16): Der Regelfall ist,
    /// dass die Person ihre Zugangsdaten selbst bekommt - genau das war der Anlass.
    [Test]
    public void Der_Haken_fuer_die_Zugangsmail_ist_vorbelegt()
    {
        var cut = Formular(null);

        Assert.That(cut.Find("input[name=einladung-senden]").HasAttribute("checked"), Is.True);
    }

    /// Mit Einladung braucht niemand ein Passwort einzugeben - es würde ohnehin niemand je
    /// erfahren. Ein Pflichtfeld dafür wäre eine Hürde ohne Zweck.
    [Test]
    public void Mit_Einladung_gibt_es_kein_Passwortfeld()
    {
        var cut = Formular(null);

        Assert.That(cut.FindAll("input[name=passwort]"), Is.Empty);
    }

    /// Und das Speichern hängt dann allein an der Mailadresse.
    [Test]
    public void Mit_Einladung_genuegt_die_Mailadresse_zum_Speichern()
    {
        var cut = Formular(null);

        Assert.That(cut.Find("form.fs-benutzer button[type=submit]").HasAttribute("disabled"), Is.True,
            "ohne Mailadresse bleibt gesperrt");

        cut.Find("input[name=email]").Change("neu@example.org");

        cut.WaitForState(() => !cut.Find("form.fs-benutzer button[type=submit]").HasAttribute("disabled"));
        Assert.Pass();
    }

    /// **Der Kern:** Der Wunsch muss beim Server ankommen - und ein Passwort muss trotzdem
    /// mitgehen, weil das Konto einen Hash braucht. Es ist ein erzeugtes, das niemand je
    /// sieht; die Person vergibt ihres über den Link.
    ///
    /// SABOTAGE: In `BenutzerFormular.razor.cs` `EinladungSenden = einladungSenden` weglassen -
    /// dann steht `"einladungSenden":false` im Rumpf und es geht nie eine Mail raus.
    [Test]
    public void Mit_Einladung_traegt_der_Aufruf_den_Wunsch_und_ein_erzeugtes_Passwort()
    {
        var cut = Formular(null);

        cut.Find("input[name=email]").Change("neu@verein.de");
        cut.Find("form.fs-benutzer").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Post), Is.True));
        var post = handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Post);
        Assert.Multiple(() =>
        {
            Assert.That(post.Rumpf, Does.Contain("\"einladungSenden\":true"));
            Assert.That(post.Rumpf, Does.Contain("\"passwort\":"), "das Konto braucht trotzdem einen Hash");
        });
    }

    /// Gegenprobe: Ohne Haken darf der Wunsch nicht mitgehen.
    [Test]
    public void Ohne_Haken_geht_kein_Versandwunsch_mit()
    {
        var cut = Formular(null);
        OhneEinladung(cut);

        cut.Find("input[name=email]").Change("neu@verein.de");
        cut.Find("input[name=passwort]").Change("abcd-efgh-ijkl-mnop");
        cut.Find("form.fs-benutzer").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Post), Is.True));
        Assert.That(handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Post).Rumpf,
            Does.Contain("\"einladungSenden\":false"));
    }

    // --- Die E-Mail aus dem Mitgliederbestand als Vorschlag (Wunsch des Nutzers vom 2026-09-18) ---
    //
    // Geprueft wird das VERHALTEN am Feldinhalt, nicht die Optik: Welche Adresse steht nach
    // der Wahl im Feld? Das ist die Frage, an der das Feature haengt.

    /// Meldet dem Formular die Wahl eines Mitglieds - so, wie das Auswahlfeld es tut.
    ///
    /// **Bewusst ueber den Rueckruf der Komponente, nicht ueber Klicks im Aufklappmenue.**
    /// Das Feld ist ein MudSelect, dessen Eintraege in einem Popover liegen; ein Test, der
    /// sich durch dieses Markup klickt, prueft MudBlazor statt unserer Verdrahtung und geht
    /// beim naechsten Versionssprung kaputt. Gefragt ist: Was tut das Formular, wenn ein
    /// Mitglied gewaehlt wurde?
    private static void WaehleMitglied(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut, int mitgliedId)
    {
        var feld = cut.FindComponents<Auswahlfeld>().Single(f => f.Instance.Name == "mitglied");
        cut.InvokeAsync(() => feld.Instance.WertChanged.InvokeAsync(mitgliedId)).Wait();
    }

    private static string EMailFeldinhalt(IRenderedComponent<Bunit.Rendering.ContainerFragment> cut) =>
        cut.Find("input[name='email']").GetAttribute("value") ?? "";

    [Test]
    public void Die_Wahl_eines_Mitglieds_schlaegt_dessen_Mailadresse_vor()
    {
        handler.Mitglieder = [Mitglied(11, "Lina", "Ahrens", "lina.ahrens@verein.de")];

        var cut = Formular(null);
        WaehleMitglied(cut, 11);

        Assert.That(EMailFeldinhalt(cut), Is.EqualTo("lina.ahrens@verein.de"));
    }

    /// Der Kern der Regel: Wer selbst getippt hat, soll das nicht verlieren. Sonst waere der
    /// Vorschlag eine Falle statt einer Hilfe.
    [Test]
    public void Eine_selbst_eingetippte_Adresse_wird_nicht_ueberschrieben()
    {
        handler.Mitglieder = [Mitglied(11, "Lina", "Ahrens", "lina.ahrens@verein.de")];

        var cut = Formular(null);
        cut.Find("input[name='email']").Change("privat@example.org");
        WaehleMitglied(cut, 11);

        Assert.That(EMailFeldinhalt(cut), Is.EqualTo("privat@example.org"));
    }

    /// Ein Mitglied ohne hinterlegte Adresse darf das Feld nicht leeren - ein Vorschlag, der
    /// etwas wegnimmt, ist keiner.
    [Test]
    public void Ein_Mitglied_ohne_Mailadresse_laesst_das_Feld_unveraendert()
    {
        handler.Mitglieder = [Mitglied(11, "Lina", "Ahrens", "lina.ahrens@verein.de"), Mitglied(12, "Tom", "Berg")];

        var cut = Formular(null);
        WaehleMitglied(cut, 11);
        WaehleMitglied(cut, 12);

        Assert.That(EMailFeldinhalt(cut), Is.EqualTo("lina.ahrens@verein.de"));
    }

    /// **Nur beim Anlegen.** Beim Bearbeiten ist die Adresse der Schluessel, mit dem sich
    /// jemand anmeldet; ein Mitgliedswechsel darf sie nicht mitziehen.
    [Test]
    public void Beim_Bearbeiten_bleibt_die_Anmeldeadresse_stehen()
    {
        handler.Mitglieder = [Mitglied(11, "Lina", "Ahrens", "lina.ahrens@verein.de")];
        handler.Konten = [Konto(email: "bestand@verein.de")];

        var cut = Formular(handler.Konten.First());
        WaehleMitglied(cut, 11);

        Assert.That(EMailFeldinhalt(cut), Is.EqualTo("bestand@verein.de"));
    }

    /// Derselbe Fall mit GELEERTEM Feld - und erst dieser deckt die Regel wirklich ab.
    ///
    /// Die Sabotageprobe am 2026-09-18 hat es gezeigt: Nimmt man die Pruefung auf
    /// `Konto is not null` heraus, bleibt der Test darueber gruen, weil beim Bearbeiten
    /// ohnehin eine Adresse im Feld steht und schon die Regel gegen das Ueberschreiben
    /// greift. Nur wenn jemand das Feld leert, zeigt sich, ob die Beschraenkung aufs
    /// Anlegen wirklich da ist.
    [Test]
    public void Beim_Bearbeiten_fuellt_ein_Mitglied_auch_ein_geleertes_Feld_nicht()
    {
        handler.Mitglieder = [Mitglied(11, "Lina", "Ahrens", "lina.ahrens@verein.de")];
        handler.Konten = [Konto(email: "bestand@verein.de")];

        var cut = Formular(handler.Konten.First());
        cut.Find("input[name='email']").Change("");
        WaehleMitglied(cut, 11);

        Assert.That(EMailFeldinhalt(cut), Is.Empty);
    }

    // --- Wer steht ueberhaupt zur Auswahl? (Befund des Nutzers vom 2026-09-18) ---

    /// Ein Konto fuer jemanden anzulegen, der ausgetreten ist, ist kein Vorgang, den es zu
    /// unterstuetzen gilt - und die Liste waere fast doppelt so lang.
    [Test]
    public void Beim_Anlegen_stehen_nur_aktive_Mitglieder_zur_Auswahl()
    {
        handler.Mitglieder =
        [
            Mitglied(11, "Lina", "Ahrens"),
            Mitglied(12, "Tom", "Berg", austritt: new DateTime(2020, 6, 30, 0, 0, 0, DateTimeKind.Utc)),
        ];

        var cut = MitDialogen<BenutzerNeu>();

        cut.WaitForAssertion(() => Assert.That(cut.FindComponents<Auswahlfeld>(), Is.Not.Empty));
        var eintraege = cut.FindComponents<Auswahlfeld>().Single(f => f.Instance.Name == "mitglied")
            .Instance.Eintraege.Select(e => e.Text);
        Assert.That(eintraege, Is.EqualTo(new[] { "Lina Ahrens" }));
    }

    /// Beim Bearbeiten kommt das bereits zugeordnete Mitglied dazu, auch wenn es ausgetreten
    /// ist: Sonst verloere das Konto beim naechsten Speichern still seine Zuordnung.
    [Test]
    public void Beim_Bearbeiten_bleibt_ein_ausgetretenes_zugeordnetes_Mitglied_waehlbar()
    {
        handler.Mitglieder =
        [
            Mitglied(11, "Lina", "Ahrens"),
            Mitglied(12, "Tom", "Berg", austritt: new DateTime(2020, 6, 30, 0, 0, 0, DateTimeKind.Utc)),
        ];
        handler.Konten = [Konto(mitglied: new(12, "Tom", "Berg"))];

        // `MitDialogen` reicht keine Parameter durch - die Seite braucht aber ihre Id.
        var cut = Render(b =>
        {
            b.OpenComponent<MudPopoverProvider>(0);
            b.CloseComponent();
            b.OpenComponent<BenutzerBearbeiten>(1);
            b.AddAttribute(2, "Id", 1);
            b.CloseComponent();
        });

        cut.WaitForAssertion(() => Assert.That(cut.FindComponents<Auswahlfeld>(), Is.Not.Empty));
        var eintraege = cut.FindComponents<Auswahlfeld>().Single(f => f.Instance.Name == "mitglied")
            .Instance.Eintraege.Select(e => e.Text);
        Assert.That(eintraege, Does.Contain("Tom Berg"), "das zugeordnete Mitglied muss bleiben");
        Assert.That(eintraege, Does.Contain("Lina Ahrens"));
    }
}
