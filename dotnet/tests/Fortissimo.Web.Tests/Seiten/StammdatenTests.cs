using Microsoft.AspNetCore.Components;
using MudBlazor;
using Fortissimo.Web.Bausteine;
using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Die Seite ist generisch: Sie kennt keine Kategorie beim Namen. Geprueft wird deshalb vor
/// allem der Wechsel - dass beim Reiterwechsel tatsaechlich die andere Kategorie geladen
/// wird und nicht nur die Beschriftung umspringt.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class StammdatenTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public List<StammdatenKategorieDto> Kategorien { get; set; } = [];
        public Dictionary<string, List<StammdatenWertDto>> Werte { get; } = [];
        public List<(HttpMethod Verfahren, string Adresse, string Rumpf)> Anfragen { get; } = [];

        /// Gesetzt heisst: Die Antwort auf die WERTE einer Kategorie wartet auf dieses Tor;
        /// die Kategorien selbst kommen weiter sofort. Jeder Handler dieser Testreihe
        /// antwortet bisher sofort - damit ist jeder Zwischenzustand einer Seite mit zwei
        /// Ladeschritten grundsaetzlich unbeobachtbar, und genau der ist hier der
        /// Gegenstand. Ab Teilplan 4d hat das jede Seite mit mehreren Ladeschritten.
        public TaskCompletionSource? Tor { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var rumpf = anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct);
            var pfad = anfrage.RequestUri!.PathAndQuery;
            Anfragen.Add((anfrage.Method, pfad, rumpf));

            if (pfad == "/api/stammdaten")
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(Kategorien, options: JsonVertrag.Optionen),
                };

            if (anfrage.Method != HttpMethod.Get)
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new StammdatenWertDto(99, 1, "neu", 10, true),
                        options: JsonVertrag.Optionen),
                };

            if (Tor is { } tor) await tor.Task;

            var key = anfrage.RequestUri.AbsolutePath.Split('/').Last();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(Werte.GetValueOrDefault(key, []), options: JsonVertrag.Optionen),
            };
        }
    }

    private ApiHandler handler = null!;


    /// **Seit dem 2026-09-15 ist das Formular eine Seite, kein Dialog.** Die Tests rendern
    /// die Formularkomponente deshalb unmittelbar statt sie ueber die Liste zu oeffnen.
    private IRenderedComponent<Bunit.Rendering.ContainerFragment> Formular(StammdatenWertDto? wert, string kategorie = "anreden")
    {
        return Render(b =>
        {
            b.OpenComponent<MudPopoverProvider>(0);
            b.CloseComponent();
            b.OpenComponent<MudDialogProvider>(1);
            b.CloseComponent();
            b.OpenComponent<StammdatenWertFormular>(2);
            b.AddAttribute(3, "Wert", wert);
            b.AddAttribute(4, "KategorieKey", kategorie);
            b.CloseComponent();
        });
    }

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler { Kategorien = [new(1, "anreden", "Anreden"), new(2, "geschlecht", "Geschlecht")] };
        handler.Werte["anreden"] = [new(10, 1, "Herr", 10, true), new(11, 1, "Frau", 20, true)];
        handler.Werte["geschlecht"] = [new(20, 2, "männlich", 10, true)];
        Services.AddSingleton(ApiMit(handler));
    }

    /// Ohne vorgewaehlte Kategorie waere die Seite beim Aufruf leer und der Benutzer muesste
    /// raten, dass er erst einen Reiter treffen muss.
    /// Die Kategorien sind seit dem Umbau auf kleine Knoepfe (wie in der Statistik) keine
    /// MudTabs mehr. Gesucht wird in der beschrifteten Gruppe, nicht unter allen Knoepfen
    /// der Seite - "Neuer Wert" steht ebenfalls als Knopf da.
    private static IReadOnlyList<AngleSharp.Dom.IElement> Kategorieknoepfe<T>(Bunit.IRenderedComponent<T> cut)
        where T : Microsoft.AspNetCore.Components.IComponent =>
        [.. cut.FindAll("[role=group][aria-label='Kategorie'] button")];

    private static AngleSharp.Dom.IElement Kategorieknopf<T>(Bunit.IRenderedComponent<T> cut, string text)
        where T : Microsoft.AspNetCore.Components.IComponent =>
        Kategorieknoepfe(cut).Single(b => b.TextContent.Contains(text));

    [Test]
    public void Startet_mit_der_ersten_Kategorie()
    {
        var cut = MitDialogen<Stammdaten>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(2)));
        Assert.That(cut.Markup, Does.Contain("Herr"));
        Assert.That(handler.Anfragen.Select(a => a.Adresse), Does.Contain("/api/stammdaten/anreden?alle=1"));
    }

    /// Der Kern der Seite. Beide Richtungen werden geprueft - die neue Kategorie ist da UND
    /// die alte ist weg; ein Reiterwechsel, der nur anhaengt, faellt damit auf.
    [Test]
    public void Ein_Reiterwechsel_laedt_die_andere_Kategorie()
    {
        var cut = MitDialogen<Stammdaten>();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(2)));

        Kategorieknopf(cut, "Geschlecht").Click();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));
        Assert.That(cut.Markup, Does.Contain("männlich"));
        Assert.That(cut.Markup, Does.Not.Contain("Herr"));
        Assert.That(handler.Anfragen.Select(a => a.Adresse), Does.Contain("/api/stammdaten/geschlecht?alle=1"));
    }

    /// Die Reiter kommen aus der Antwort, nicht aus einer Liste im Code - eine neue Kategorie
    /// in der Datenbank muss ohne Codeaenderung erscheinen.
    [Test]
    public void Die_Reiter_kommen_aus_der_Antwort()
    {
        handler.Kategorien = [.. handler.Kategorien, new(3, "jackengroessen", "Jackengrößen")];

        var cut = MitDialogen<Stammdaten>();

        cut.WaitForAssertion(() => Assert.That(Kategorieknoepfe(cut), Has.Count.EqualTo(3)));
        Assert.That(Kategorieknoepfe(cut).Select(t => t.TextContent.Trim()),
            Is.EqualTo(new[] { "Anreden", "Geschlecht", "Jackengrößen" }));
    }

    /// Mit ?alle=1: Ein abgeschalteter Wert muss auf der Pflegeseite sichtbar bleiben, sonst
    /// liesse er sich nie wieder einschalten.
    [Test]
    public void Zeigt_auch_abgeschaltete_Werte()
    {
        handler.Werte["anreden"] = [new(10, 1, "Herr", 10, true), new(12, 1, "Fräulein", 30, false)];

        var cut = MitDialogen<Stammdaten>();

        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(2)));
        Assert.That(cut.Markup, Does.Contain("Inaktiv"));
    }

    /// **Seit dem 2026-09-15 fuehrt der Zeilenklick auf eine Seite** statt einen Dialog zu
    /// oeffnen. Die Kategorie steht dabei im Pfad, weil der Rueckweg denselben Reiter
    /// wieder oeffnen soll.
    [Test]
    public void Ein_Zeilenklick_fuehrt_auf_die_Formularseite()
    {
        var cut = MitDialogen<Stammdaten>();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(2)));
        Assert.That(cut.FindAll("form.fs-stammdatenwert"), Is.Empty, "Die Liste zeigt kein Formular.");

        cut.FindAll("tbody tr")[0].Click();

        var navigation = (Bunit.TestDoubles.BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.EndWith("/stammdaten/anreden/10/bearbeiten"));
    }

    /// Beim Anlegen muss die aktuelle Kategorie in die Adresse - sonst landet der neue Wert
    /// stillschweigend in der ersten. Genau deshalb wird hier vorher der Reiter gewechselt.
    [Test]
    public void Ein_neuer_Wert_landet_in_der_gewaehlten_Kategorie()
    {
        var cut = MitDialogen<Stammdaten>();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(2)));
        Kategorieknopf(cut, "Geschlecht").Click();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1)));

        cut.FindAll("button").Single(b => b.TextContent.Contains("Neuer Wert")).Click();

        // Die Kategorie muss im PFAD stehen - sonst landete der neue Wert in der ersten.
        var navigation = (Bunit.TestDoubles.BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.EndWith("/stammdaten/geschlecht/neu"));
    }

    /// Die andere Haelfte derselben Zusicherung: Das Formular legt in DER Kategorie an, die
    /// ihm der Pfad mitgibt. Bewusst ein eigener Test - zwei Komponentenbaeume mit eigenem
    /// Popover-Anbieter im selben Testfall gehen bUnit nicht zusammen ("There is already a
    /// subscriber to the content with the given section ID").
    [Test]
    public void Das_Formular_legt_in_der_uebergebenen_Kategorie_an()
    {
        var cut = Formular(null, "geschlecht");

        cut.Find("input[name=wert]").Change("unbestimmt");
        cut.Find("form.fs-stammdatenwert").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Post), Is.True));
        var post = handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Post);
        Assert.That(post.Adresse, Is.EqualTo("/api/stammdaten/geschlecht"));
    }

    /// Der Aenderungspfad geht ueber die Id des Werts, nicht ueber die Kategorie.
    [Test]
    public void Speichern_schickt_nur_das_geaenderte_Feld_an_werte_id()
    {
        var cut = Formular(new StammdatenWertDto(10, 1, "Herr", 10, true));

        cut.Find("input[name=wert]").Change("Herrn");
        cut.Find("form.fs-stammdatenwert").Submit();

        cut.WaitForAssertion(() => Assert.That(handler.Anfragen.Any(a => a.Verfahren == HttpMethod.Patch), Is.True));
        var patch = handler.Anfragen.Last(a => a.Verfahren == HttpMethod.Patch);
        Assert.That(patch.Adresse, Is.EqualTo("/api/stammdaten/werte/10"));
        Assert.That(patch.Rumpf, Does.Contain("\"wert\":\"Herrn\""));
        Assert.That(patch.Rumpf, Does.Not.Contain("sortierung"), "Die unveraenderte Sortierung darf nicht mitgehen.");
    }

    /// Der Kern des Umbaus aus Teilplan 4c, und bis hierher ohne Netz: Die aeussere
    /// Bedingung der Seite ist bewusst nur `kategorien.Count == 0` und nicht zusaetzlich
    /// `laeuft` - sonst verschwaende beim Kategoriewechsel die ganze Reiterleiste, weil
    /// Stammdaten.razor.cs dasselbe Feld `laeuft` fuer beide Ladeschritte benutzt.
    ///
    /// Kein bestehender Test konnte das halten: Sie fahren alle gegen einen Handler, der
    /// sofort antwortet, und `WaitForAssertion` sieht nur den Endzustand. Die gewarnte
    /// Fassung (`laeuft || fehler is not null || kategorien.Count == 0`) liess 319 von 319
    /// Tests gruen. Dieser Test haelt das Laden der Werte an und schaut hin, waehrend es
    /// laeuft - gegen die gewarnte Fassung wird er rot.
    [Test]
    public void Die_Reiterleiste_bleibt_beim_Kategoriewechsel_stehen()
    {
        var cut = MitDialogen<Stammdaten>();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 2);

        handler.Tor = new TaskCompletionSource();
        Kategorieknopf(cut, "Geschlecht").Click();

        cut.WaitForState(() => cut.FindAll("div[role=status]").Count > 0);
        Assert.Multiple(() =>
        {
            Assert.That(Kategorieknoepfe(cut), Has.Count.EqualTo(2),
                "Die Kategorieauswahl darf beim Wechsel nicht verschwinden.");
            // Die Ladeanzeige steht unter der Auswahl. Seit dem Umbau auf eine Knopfreihe
            // gibt es kein tabpanel mehr, in dem sie stehen koennte - und damit auch nicht
            // mehr die Sackgasse, die ein leeres Panel fuer ein Vorleseprogramm war.
            Assert.That(cut.FindAll("div[role=status]"), Is.Not.Empty);
            Assert.That(Kategorieknoepfe(cut).Single(b => b.GetAttribute("aria-pressed") == "true").TextContent.Trim(),
                Is.EqualTo("Geschlecht"));
        });

        handler.Tor.SetResult();
        cut.WaitForState(() => cut.FindAll("tbody tr").Count == 1);
    }

    /// Befund B7: Der Umbau aus 4c brachte diesen Satz neu mit, und kein Test las ihn - der
    /// einzige Test fuer diesen Fall prueft den gesperrten Knopf.
    [Test]
    public void Ohne_Kategorien_steht_ein_Satz_statt_einer_leeren_Seite()
    {
        handler.Kategorien = [];

        var cut = MitDialogen<Stammdaten>();

        cut.WaitForState(() => cut.FindAll("div[role=status]").Count == 0);
        Assert.That(cut.Markup, Does.Contain("Noch keine Stammdaten-Kategorien vorhanden."));
    }

    /// Ohne Kategorien gibt es nichts zu pflegen - dann darf der Knopf nicht in ein leeres
    /// Anlegen fuehren.
    [Test]
    public void Ohne_Kategorien_ist_der_Neu_Knopf_gesperrt()
    {
        handler.Kategorien = [];

        var cut = MitDialogen<Stammdaten>();

        cut.WaitForAssertion(() => Assert.That(Kategorieknoepfe(cut), Is.Empty));
        Assert.That(cut.FindAll("button").Single(b => b.TextContent.Contains("Neuer Wert")).HasAttribute("disabled"),
            Is.True);
    }

    [Test]
    public void Uebersteht_einen_Netzwerkfehler_beim_Laden()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = MitDialogen<Stammdaten>();

        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Die Daten konnten nicht geladen werden.")));
    }

    /// Befund B2 der Nachpruefung von 4c, hier als Bestandsproblem seit 4b: Der Stern am
    /// Pflichtfeld versprach eine Pruefung, die es nicht gab. Jetzt sperrt das leere Feld
    /// den Knopf - die Regel selbst steht in `FormularDialog`/`Pflichtfeld`.
    [Test]
    public void Ohne_Wert_bleibt_das_Speichern_gesperrt()
    {
        var cut = Formular(null);

        Assert.That(cut.Find("form.fs-stammdatenwert button[type=submit]").HasAttribute("disabled"), Is.True,
            "Das leere Pflichtfeld sperrt das Speichern.");

        cut.Find("input[name=wert]").Change("Frau");

        cut.WaitForState(() => !cut.Find("form.fs-stammdatenwert button[type=submit]").HasAttribute("disabled"));
        Assert.Pass();
    }
}
