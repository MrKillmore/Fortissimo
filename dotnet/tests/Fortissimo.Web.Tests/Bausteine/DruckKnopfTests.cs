using System.Net;
using Bunit;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Bausteine;

/// Der Druckknopf hat drei Zusagen: Ohne DruckTitel ist er gar nicht da, er druckt nur die
/// sichtbaren Spalten, und er druckt nur die gefilterten Zeilen. Geprueft wird der
/// tatsaechlich gesendete Rumpf - das PDF selbst ist Sache des Servers und dort geprueft.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class DruckKnopfTests : SeitenTestBasis
{
    private sealed record Mitglied(string Nachname, string Register);

    private sealed class Mitschreiber : HttpMessageHandler
    {
        public List<(string Adresse, string Rumpf)> Anfragen { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage anfrage, CancellationToken ct)
        {
            Anfragen.Add((anfrage.RequestUri!.PathAndQuery,
                anfrage.Content is null ? "" : await anfrage.Content.ReadAsStringAsync(ct)));
            // Vier Bytes, die wie ein PDF anfangen ("%PDF") - mehr braucht der Test nicht.
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([37, 80, 68, 70]) };
        }
    }

    private static readonly List<Mitglied> Drei =
    [
        new("Zeiler", "Trommel"), new("Ahrens", "Flöte"), new("Möller", "Trommel"),
    ];

    private Mitschreiber handler = null!;

    [SetUp]
    public void Setup()
    {
        handler = new Mitschreiber();
        Services.AddSingleton(ApiMit(handler));
    }

    private IRenderedComponent<Tabelle<Mitglied>> Gerendert(string? druckTitel) =>
        Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "druck")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten,
            [
                new Spalte<Mitglied>("Nachname", m => m.Nachname),
                new Spalte<Mitglied>("Register", m => m.Register, StandardVerborgen: true),
            ])
            .Add(t => t.DruckTitel, druckTitel));

    /// Die Gegenprobe zu allem Weiteren: Ohne DruckTitel darf der Knopf nicht erscheinen -
    /// und nur deshalb kommen die 33 anderen Listen ohne Api und Dateien aus.
    [Test]
    public void Ohne_DruckTitel_gibt_es_keinen_Knopf()
    {
        var tabelle = Gerendert(null);
        Assert.That(tabelle.FindAll("button").Any(b => b.TextContent.Contains("Drucken")), Is.False);
    }

    [Test]
    public void Druckt_nur_die_sichtbaren_Spalten()
    {
        var tabelle = Gerendert("Mitglieder");

        tabelle.FindAll("button").Single(b => b.TextContent.Contains("Drucken")).Click();

        tabelle.WaitForAssertion(() => Assert.That(handler.Anfragen, Has.Count.EqualTo(1)));
        Assert.That(handler.Anfragen[0].Adresse, Is.EqualTo("/api/pdf/liste"));
        var rumpf = handler.Anfragen[0].Rumpf;
        Assert.That(rumpf, Does.Contain("\"spalten\":[\"Nachname\"]"));
        Assert.That(rumpf, Does.Not.Contain("Register"), "Eine ausgeblendete Spalte darf nicht gedruckt werden.");
        Assert.That(rumpf, Does.Contain("Zeiler"));
    }

    /// Gedruckt wird, was die Tabelle zeigt - nicht, was sie bekommen hat. Der Test laeuft
    /// auf denselben drei Zeilen wie der vorige und erwartet das Gegenteil: dort ist
    /// "Zeiler" dabei, hier darf er es nicht sein.
    [Test]
    public void Druckt_nur_die_gefilterten_Zeilen()
    {
        var tabelle = Gerendert("Mitglieder");
        tabelle.Find("input[type=search]").Input("Ahrens");
        tabelle.WaitForAssertion(() => Assert.That(tabelle.FindAll("tbody tr"), Has.Count.EqualTo(1)));

        tabelle.FindAll("button").Single(b => b.TextContent.Contains("Drucken")).Click();

        tabelle.WaitForAssertion(() => Assert.That(handler.Anfragen, Has.Count.EqualTo(1)));
        var rumpf = handler.Anfragen[0].Rumpf;
        Assert.That(rumpf, Does.Contain("Ahrens"));
        Assert.That(rumpf, Does.Not.Contain("Zeiler"), "Weggefilterte Zeilen duerfen nicht gedruckt werden.");
    }

    /// Mit drei Zeilen kann die Blaetterung gar nicht greifen - ein Vertipper
    /// FilteredItems -> CurrentPageItems in DruckZeilen bliebe unbemerkt, und der Ausdruck
    /// eines Terminarchivs mit 1259 Zeilen waere still auf die erste Seite gekuerzt
    /// (Abschlusspruefung 4b, KLEIN 4). 26 Zeilen reichen, weil PageSizeOptions bei 25
    /// beginnt - die 26. faellt so auf die zweite Seite, ohne dass sie je aufgerufen wird.
    [Test]
    public void Druckt_auch_eine_Zeile_jenseits_der_ersten_Seite()
    {
        var viele = Enumerable.Range(1, 26).Select(i => new Mitglied($"Person{i:00}", "Trommel")).ToList();
        var tabelle = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "druck-viele")
            .Add(t => t.Items, viele)
            .Add(t => t.Spalten, [new Spalte<Mitglied>("Nachname", m => m.Nachname)])
            .Add(t => t.DruckTitel, "Mitglieder"));

        tabelle.FindAll("button").Single(b => b.TextContent.Contains("Drucken")).Click();

        tabelle.WaitForAssertion(() => Assert.That(handler.Anfragen, Has.Count.EqualTo(1)));
        Assert.That(handler.Anfragen[0].Rumpf, Does.Contain("Person26"),
            "Die 26. Zeile muss mitgedruckt werden, auch wenn sie ausserhalb der ersten Seite liegt.");
    }

    /// Die vierte Zusage, bis zur Nachpruefung von 4c ungeprueft (Befund B6): `ImmerSuchen`
    /// speist NUR die Suche. Spalte und Zellen bleiben aus dem Ausdruck heraus - sonst
    /// stuenden Verlag und Arrangeur im Ausdruck des Notenarchivs, obwohl sie auf dem Schirm
    /// ausgeblendet sind, und Spaltenkopf und Zellen waeren zwischen Ausdruck und Bildschirm
    /// verschoben.
    ///
    /// SABOTAGE, gegen die dieser Test rot wird: `DruckSpalten`/`DruckZeilen` in
    /// Tabelle.razor.cs von `Sichtbare` auf `Durchsuchte` umstellen (gegen die alte Fassung
    /// der Reihe blieben 272 von 272 gruen).
    [Test]
    public void Eine_Spalte_mit_ImmerSuchen_wird_nicht_gedruckt()
    {
        var tabelle = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "druck-immersuchen")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten,
            [
                new Spalte<Mitglied>("Nachname", m => m.Nachname),
                new Spalte<Mitglied>("Register", m => m.Register, StandardVerborgen: true, ImmerSuchen: true),
            ])
            .Add(t => t.DruckTitel, "Mitglieder"));

        // Die Kennzeichnung wirkt wirklich - sonst prueft der Test nur eine gewoehnliche
        // verborgene Spalte (das tut `Druckt_nur_die_sichtbaren_Spalten` schon).
        tabelle.Find("input[type=search]").Input("Trommel");
        Assert.That(tabelle.FindAll("tbody tr"), Has.Count.EqualTo(2));
        tabelle.Find("input[type=search]").Input("");

        tabelle.FindAll("button").Single(b => b.TextContent.Contains("Drucken")).Click();

        tabelle.WaitForAssertion(() => Assert.That(handler.Anfragen, Has.Count.EqualTo(1)));
        var rumpf = handler.Anfragen[0].Rumpf;
        Assert.Multiple(() =>
        {
            Assert.That(rumpf, Does.Contain("\"spalten\":[\"Nachname\"]"));
            Assert.That(rumpf, Does.Not.Contain("Register"), "Der Spaltenkopf gehoert nicht in den Ausdruck.");
            Assert.That(rumpf, Does.Not.Contain("Trommel"), "Und die Zellen ebenso wenig.");
        });
    }

    /// Die Kehrseite von `Tabelle.Zeilenaktionen` (Befund S1-4): Der Loeschknopf einer Zeile
    /// ist KEINE Spalte und darf darum auch nicht mitgedruckt werden - sonst stuende im
    /// Ausdruck der Zusagenliste eine leere Spalte mit der Ueberschrift "Löschen".
    ///
    /// SABOTAGE, gegen die dieser Test rot wird: den Knopf wieder als
    /// `new Spalte<Mitglied>("Löschen", _ => "") { Inhalt = … }` in `Spalten` legen.
    [Test]
    public void Zeilenaktionen_werden_nicht_gedruckt()
    {
        var tabelle = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "druck-zeilenaktionen")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten,
            [
                new Spalte<Mitglied>("Nachname", m => m.Nachname),
                new Spalte<Mitglied>("Register", m => m.Register),
            ])
            .Add(t => t.DruckTitel, "Mitglieder")
            .Add(t => t.Zeilenaktionen, (RenderFragment<Mitglied>)(m => builder => builder.AddContent(0, "Löschen"))));

        // Die Zeilenaktion ist wirklich da - sonst prueft der Test eine Tabelle ohne sie.
        Assert.That(tabelle.FindAll("tbody tr")[0].QuerySelectorAll("td"), Has.Count.EqualTo(3));

        tabelle.FindAll("button").Single(b => b.TextContent.Contains("Drucken")).Click();

        tabelle.WaitForState(() => handler.Anfragen.Count == 1);
        var rumpf = handler.Anfragen[0].Rumpf;
        Assert.Multiple(() =>
        {
            Assert.That(rumpf, Does.Contain("\"spalten\":[\"Nachname\",\"Register\"]"));
            // ASCII-Zusicherung: Der JSON-Vertrag escapt den Umlaut im Rumpf, "Löschen"
            // traefe darum nie.
            Assert.That(rumpf, Does.Not.Contain("schen"), "Der Loeschknopf gehoert nicht in den Ausdruck.");
        });
    }

    // --- Vorschau statt Download (v3.1.14) --------------------------------------------
    //
    // Bis dahin legte ein Klick auf „Drucken" die Datei unmittelbar im Download-Ordner ab.
    // Wer nur nachsehen wollte, ob die richtigen Spalten drin sind, sammelte dort Dateien
    // an - ein Klick, den man nicht zurücknehmen kann. Der Nutzer am 2026-09-16: „dass
    // erst ein preview angezeigt wird und nicht gleich ein pdf-download gemacht wird".

    /// **Der Kern:** Nach dem Drucken steht ein Vorschaufenster da - und es wird NICHT
    /// heruntergeladen. Der Download läuft über `Dateien.Speichere` und damit über den
    /// JS-Aufruf `fortissimoDateien.speichere`; dass er ausbleibt, ist die eigentliche
    /// Zusage.
    ///
    /// SABOTAGE: In `DruckKnopf.Drucken` wieder `Dateien.Speichere(...)` aufrufen - dann
    /// erscheint kein Dialog und der JS-Aufruf steht in der Aufzeichnung.
    [Test]
    public async Task Drucken_zeigt_eine_Vorschau_und_laedt_nicht_herunter()
    {
        var tabelle = Gerendert("Mitglieder");
        await tabelle.FindAll("button").Single(b => b.TextContent.Contains("Drucken")).ClickAsync(new());

        tabelle.WaitForAssertion(() => Assert.That(handler.Anfragen, Is.Not.Empty));

        Assert.Multiple(() =>
        {
            Assert.That(JSInterop.Invocations.Count(i => i.Identifier == "speichere"), Is.Zero,
                "es darf nichts im Download-Ordner landen, bevor jemand es sehen konnte");
            Assert.That(handler.Anfragen[0].Adresse, Does.Contain("pdf/liste"),
                "erzeugt wird trotzdem - nur eben zum Ansehen");
        });
    }

}
