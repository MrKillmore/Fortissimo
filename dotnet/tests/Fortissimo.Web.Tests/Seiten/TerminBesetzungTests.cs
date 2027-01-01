using System.Net;
using System.Net.Http.Json;
using Bunit;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Termine;
using Fortissimo.Web.Seiten.Verwaltung;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Seiten;

/// Der Besetzungsblock unter dem Terminformular (Seiten/Verwaltung/TerminBesetzung.razor).
///
/// Geprueft wird die WIRKUNG: welche Zahl in welcher Zeile steht, ob die Unterschreitung
/// gekennzeichnet ist und ob die Kennzeichnung wirklich an der Zahl haengt - nicht, ob
/// irgendwo eine Klasse vorkommt.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TerminBesetzungTests : SeitenTestBasis
{
    private sealed class ApiHandler : HttpMessageHandler
    {
        public TerminBesetzungDto Besetzung { get; set; } = new(41, "Marsch",
        [
            new BesetzungZeileDto(7, "Flöte", 1, Zugesagt: 4, Abgesagt: 2, NichtBeantwortet: 1, Anwesend: 6, Mindestanzahl: 3),
            new BesetzungZeileDto(8, "Trommel", 2, Zugesagt: 1, Abgesagt: 0, NichtBeantwortet: 5, Anwesend: 7, Mindestanzahl: 4),
        ]);

        public bool Faellt { get; set; }

        public List<string> Anfragen { get; } = [];

        /// Pfad UND Verfahren; alles Uebrige wirft. Ein Sammelzweig beantwortete hier jede
        /// beliebige Adresse mit derselben Besetzung - dass der Block ueberhaupt
        /// `termine/{id}/besetzung` holt, waere damit nicht mehr belegt.
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            var pfad = anfrage.RequestUri!.AbsolutePath;
            Anfragen.Add($"{anfrage.Method} {pfad}");

            if (anfrage.Method == HttpMethod.Get && pfad.EndsWith("/termine/7/besetzung", StringComparison.Ordinal))
                return Task.FromResult(Faellt
                    ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent("""{"statusCode":500,"message":"Besetzung nicht erreichbar"}""",
                            System.Text.Encoding.UTF8, "application/json"),
                    }
                    : new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(Besetzung, options: JsonVertrag.Optionen),
                    });

            throw new InvalidOperationException($"unerwartete Anfrage: {anfrage.Method} {pfad}");
        }
    }

    private ApiHandler handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new ApiHandler();
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<TerminBesetzung> Block() =>
        Render<TerminBesetzung>(b =>
        {
            b.OpenComponent<TerminBesetzung>(0);
            b.AddAttribute(1, "TerminId", 7);
            b.CloseComponent();
        });

    private static AngleSharp.Dom.IElement Zeile(IRenderedComponent<TerminBesetzung> cut, string schluessel) =>
        cut.Find($"[data-zeile='{schluessel}']");

    /// Die Zahlen stehen in getrennten Traegern - haette die Oberflaeche zwei davon
    /// vertauscht, faenden diese drei Zusicherungen es. Die Fixture gibt jeder Spalte eine
    /// ANDERE Zahl, genau dafuer.
    [Test]
    public void Jede_Zeile_zeigt_Zugesagt_Abgesagt_und_Unbeantwortetes_getrennt()
    {
        var cut = Block();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("[data-zeile]"), Has.Count.EqualTo(2)));

        var floete = Zeile(cut, "7-1");
        Assert.Multiple(() =>
        {
            Assert.That(floete.QuerySelector("[data-zugesagt]")!.GetAttribute("data-zugesagt"), Is.EqualTo("4"));
            Assert.That(floete.QuerySelector("[data-abgesagt]")!.GetAttribute("data-abgesagt"), Is.EqualTo("2"));
            Assert.That(floete.QuerySelector("[data-offen]")!.GetAttribute("data-offen"), Is.EqualTo("1"));
            // Die Anwesenheit ist eine EIGENE Zahl - in der Fixture absichtlich groesser als
            // die Zusagen, damit sie sich von keiner anderen Spalte ableiten laesst.
            Assert.That(floete.QuerySelector("[data-anwesend]")!.GetAttribute("data-anwesend"), Is.EqualTo("6"));
            Assert.That(floete.QuerySelector("[data-mindest]")!.GetAttribute("data-mindest"), Is.EqualTo("3"));
            Assert.That(floete.TextContent, Does.Contain("Flöte · 1. Stimme"));
        });
    }

    /// Die Tabelle traegt die sieben Spaltenueberschriften. Die Zahlenspalten sind abgekuerzt,
    /// damit sie schmal bleiben; das ausgeschriebene Wort steht in `title`.
    ///
    /// Bewusst NICHT geprueft: an welcher Stelle im DOM welche Zelle steht, wie breit die
    /// Spalten sind oder ob sie buendig untereinander stehen. bUnit rechnet kein CSS, und
    /// die Optik sieht sich der Nutzer selbst an - eine gemessene Buendigkeit war schon
    /// einmal richtig und trotzdem wertlos, weil die Tabelle daneben schlecht aussah.
    [Test]
    public void Die_Tabelle_traegt_die_sieben_Spaltenueberschriften()
    {
        var cut = Block();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("[data-zeile]"), Has.Count.EqualTo(2)));

        var koepfe = cut.FindAll(".fs-besetzung thead th").Select(k => k.TextContent.Trim()).ToList();
        Assert.That(koepfe, Is.EqualTo(new[]
        {
            "Instrument", "Zu.", "Ab.", "Offen", "Anw.", "Min.", "Max.",
        }));

        // Die Abkuerzung darf das Wort nicht verschlucken: Wer den Kopf vorgelesen bekommt
        // oder mit dem Zeiger darauf verweilt, braucht die ausgeschriebene Bedeutung.
        var titel = cut.FindAll(".fs-besetzung thead th").Skip(1)
            .Select(k => k.GetAttribute("title")).ToList();
        Assert.That(titel, Is.EqualTo(new[]
        {
            "Zugesagt", "Abgesagt", "Nicht beantwortet", "Tatsächlich anwesend",
            "Mindestanzahl", "Gefragte insgesamt",
        }));
    }

    /// Die letzte Spalte zeigt, wie viele fuer diese Besetzung ueberhaupt zur Verfuegung
    /// stehen - also alle GEFRAGTEN, egal ob sie schon geantwortet haben: 4 + 2 + 1 = 7.
    ///
    /// Nicht alle Vereinsmitglieder mit passender Zuordnung: Zu einer Vorstandssitzung wird
    /// ein anderer Kreis eingeladen, eine Zahl aus dem Gesamtbestand waere dort falsch.
    [Test]
    public void Die_letzte_Spalte_zaehlt_alle_Gefragten_dieser_Besetzung()
    {
        handler.Besetzung = new TerminBesetzungDto(41, "Marsch",
            [new BesetzungZeileDto(7, "Flöte", 1, 4, 2, 1, 6, 3)]);

        var cut = Block();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("[data-zeile]"), Has.Count.EqualTo(1)));

        Assert.That(Zeile(cut, "7-1").QuerySelector("[data-moeglich]")!.GetAttribute("data-moeglich"),
            Is.EqualTo("7"));
    }

    /// Die Summenzeile addiert jede Zahlenspalte.
    ///
    /// Bei der Mindestanzahl zaehlen nur die Zeilen mit, die eine hinterlegt haben - eine Zeile
    /// ohne Vorgabe ist keine Vorgabe von Null. Die zweite Zeile hier hat deshalb bewusst keine.
    [Test]
    public void Die_Summenzeile_addiert_jede_Spalte()
    {
        handler.Besetzung = new TerminBesetzungDto(41, "Marsch",
        [
            new BesetzungZeileDto(7, "Flöte", 1, 4, 2, 1, 6, 3),
            new BesetzungZeileDto(8, "Trommel", 2, 5, 0, 3, 2, null),
        ]);

        var cut = Block();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("[data-zeile]"), Has.Count.EqualTo(2)));

        var summe = cut.Find("[data-summe]");
        Assert.Multiple(() =>
        {
            Assert.That(summe.QuerySelector("[data-summe-zugesagt]")!.GetAttribute("data-summe-zugesagt"), Is.EqualTo("9"));
            Assert.That(summe.QuerySelector("[data-summe-abgesagt]")!.GetAttribute("data-summe-abgesagt"), Is.EqualTo("2"));
            Assert.That(summe.QuerySelector("[data-summe-offen]")!.GetAttribute("data-summe-offen"), Is.EqualTo("4"));
            Assert.That(summe.QuerySelector("[data-summe-anwesend]")!.GetAttribute("data-summe-anwesend"), Is.EqualTo("8"));
            Assert.That(summe.QuerySelector("[data-summe-mindest]")!.GetAttribute("data-summe-mindest"), Is.EqualTo("3"),
                "die Zeile ohne Mindestanzahl zaehlt als nichts, nicht als Null");
            // 4+2+1 aus der ersten Zeile, 5+0+3 aus der zweiten.
            Assert.That(summe.QuerySelector("[data-summe-moeglich]")!.GetAttribute("data-summe-moeglich"), Is.EqualTo("15"));
        });
    }

    /// Farbe ist nie der einzige Traeger: Die Zeile muss die Unterschreitung auch ohne
    /// Farbwahrnehmung nennen. Geprueft wird das WORT, nicht die Klasse.
    [Test]
    public void Die_Unterschreitung_steht_auch_im_Klartext()
    {
        handler.Besetzung = new TerminBesetzungDto(41, "Marsch",
        [
            new BesetzungZeileDto(7, "Flöte", 1, 1, 0, 0, Anwesend: 1, Mindestanzahl: 3),
            new BesetzungZeileDto(8, "Trommel", 2, 9, 0, 0, Anwesend: 9, Mindestanzahl: 4),
        ]);

        var cut = Block();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("[data-zeile]"), Has.Count.EqualTo(2)));

        Assert.Multiple(() =>
        {
            Assert.That(Zeile(cut, "7-1").TextContent, Does.Contain("unterbesetzt"));
            Assert.That(Zeile(cut, "8-2").TextContent, Does.Not.Contain("unterbesetzt"));
        });
    }

    /// Ohne Mindestanzahl gibt es nichts zu unterschreiten - auch dann nicht, wenn niemand
    /// zugesagt hat.
    ///
    /// Sichtbar steht ein Gedankenstrich - der Satz "Keine Mindestanzahl" waere breiter als
    /// die Spalte. Verloren geht er nicht: er steht unsichtbar daneben, sonst hoerte ein
    /// Vorleseprogramm an dieser Stelle nur "Strich".
    [Test]
    public void Ohne_Mindestanzahl_steht_ein_Gedankenstrich_und_die_Zeile_bleibt_unmarkiert()
    {
        handler.Besetzung = new TerminBesetzungDto(41, "Marsch",
            [new BesetzungZeileDto(7, "Flöte", 1, 0, 0, 3, Anwesend: 0, Mindestanzahl: null)]);

        var cut = Block();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll("[data-zeile]"), Has.Count.EqualTo(1)));

        var mindestzelle = Zeile(cut, "7-1").QuerySelector(".fs-nurvorlesen")!.ParentElement!;
        Assert.Multiple(() =>
        {
            Assert.That(Zeile(cut, "7-1").ClassList, Does.Not.Contain("fs-unterbesetzt"));
            Assert.That(mindestzelle.HasAttribute("data-mindest"), Is.False,
                "ohne Mindestanzahl gibt es keine Zahl zu tragen");
            Assert.That(mindestzelle.QuerySelector("[aria-hidden='true']")!.TextContent,
                Is.EqualTo("–"));
            Assert.That(mindestzelle.QuerySelector(".fs-nurvorlesen")!.TextContent,
                Is.EqualTo("Keine Mindestanzahl"));
        });
    }

    /// Fehlt die Vortragsart, steht dort ein Klartexthinweis mit dem Weg dorthin - und
    /// ausdruecklich KEINE Zahl. Wuerde hier ueber alle Vortragsarten summiert, zaehlte ein
    /// Mitglied so oft, wie es Vortragsarten hat.
    [Test]
    public void Ohne_Vortragsart_steht_ein_Hinweis_statt_Zahlen()
    {
        handler.Besetzung = new TerminBesetzungDto(null, null, []);

        var cut = Block();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".fs-ohne-vortragsart"), Has.Count.EqualTo(1)));

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find(".fs-ohne-vortragsart").TextContent, Does.Contain("keine Vortragsart"));
            Assert.That(cut.Find(".fs-ohne-vortragsart").TextContent, Does.Contain("Terminarten"));
            Assert.That(cut.FindAll("[data-zeile]"), Is.Empty, "ohne Vortragsart wird nichts gezaehlt");
            Assert.That(cut.Find(".fs-ohne-vortragsart a").GetAttribute("href"), Does.Contain("terminarten"));
        });
    }

    [Test]
    public void Mit_Vortragsart_aber_ohne_Zeilen_steht_eine_Erklaerung()
    {
        handler.Besetzung = new TerminBesetzungDto(41, "Marsch", []);

        var cut = Block();
        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("ist niemand zugeordnet")));
        Assert.That(cut.FindAll(".fs-ohne-vortragsart"), Is.Empty,
            "der Hinweis zur fehlenden Vortragsart darf hier NICHT stehen");
    }

    /// Ein Ladefehler meldet sich, statt stumm eine leere Liste zu zeigen.
    [Test]
    public void Ein_Ladefehler_wird_gemeldet()
    {
        handler.Faellt = true;

        var cut = Block();
        cut.WaitForAssertion(() => Assert.That(cut.FindAll(".fs-nachladefehler"), Has.Count.EqualTo(1)));
        Assert.That(cut.Find(".fs-nachladefehler").TextContent, Does.Contain("Besetzung nicht erreichbar"));
    }

    /// Auch ein Verbindungsabbruch (kein Fehlerstatus, sondern eine geworfene Ausnahme) darf
    /// den Block nicht umreissen - `Ladehelfer.Fehlermeldung` faengt breit.
    [Test]
    public void Ein_Netzwerkfehler_reisst_den_Block_nicht_um()
    {
        Services.AddSingleton(ApiMit(new NetzwerkfehlerHandler()));

        var cut = Block();
        cut.WaitForAssertion(() => Assert.That(cut.Markup, Does.Contain("Die Besetzung konnte nicht geladen werden.")));
    }
}
