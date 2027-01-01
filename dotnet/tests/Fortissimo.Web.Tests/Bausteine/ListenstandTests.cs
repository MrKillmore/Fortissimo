using Bunit;
using Microsoft.AspNetCore.Components;
using Fortissimo.Web.Bausteine;
using Microsoft.Extensions.DependencyInjection;

namespace Fortissimo.Web.Tests.Bausteine;

/// Eine Liste soll so wieder aufgehen, wie man sie verlassen hat.
///
/// **Warum** (Nutzer am 2026-09-19): "Wenn man in Tabellen arbeitet und dann in das
/// Einzelformular geht, muss überall die Möglichkeit sein, wieder zur Liste
/// zurückzuspringen, und zwar genau mit der Selektion/Einstellung, wie man sie verlassen
/// hat - auch beim Paging."
///
/// Geprüft wird das VERHALTEN: Was steht im Suchfeld, welche Zeilen sind zu sehen, was
/// wurde gespeichert. Nicht, wie MudTable das intern macht.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ListenstandTests : SeitenTestBasis
{
    private sealed record Zeile(int Id, string Name);

    private ListenstandspeicherFake speicher = null!;

    /// 60 Zeilen, damit es mehr als die 25 je Seite sind - unter der Blättergrenze wäre
    /// jede Aussage über das Blättern wertlos.
    private static readonly List<Zeile> Viele =
        [.. Enumerable.Range(1, 60).Select(i => new Zeile(i, $"Person {i:00}"))];

    [SetUp]
    public void Setup()
    {
        speicher = new ListenstandspeicherFake();
        Services.AddSingleton<IListenstandspeicher>(speicher);
    }

    private IRenderedComponent<Tabelle<Zeile>> Gerendert(string? vorauswahl = null,
        EventCallback<string?>? zurueck = null) =>
        Render<Tabelle<Zeile>>(p =>
        {
            p.Add(t => t.SpeicherId, "probeliste");
            p.Add(t => t.Items, (IReadOnlyList<Zeile>)Viele);
            p.Add(t => t.Spalten, (IReadOnlyList<Spalte<Zeile>>)[new Spalte<Zeile>("Name", z => z.Name)]);
            if (vorauswahl is not null) p.Add(t => t.Vorauswahl, vorauswahl);
            if (zurueck is { } r) p.Add(t => t.VorauswahlWiederhergestellt, r);
        });

    [Test]
    public void Der_Suchtext_steht_beim_Wiederkommen_wieder_im_Feld()
    {
        speicher.Setze("probeliste", new Listenstand(Suche: "Person 42"));

        var cut = Gerendert();

        Assert.That(cut.Find("input[type=search]").GetAttribute("value"), Is.EqualTo("Person 42"));
    }

    /// Der Kern der Beschwerde: Das Suchfeld allein genügt nicht - die Liste muss auch
    /// gefiltert sein. Ein wiederhergestellter Text ohne Wirkung wäre eine Attrappe.
    [Test]
    public void Der_wiederhergestellte_Suchtext_filtert_auch()
    {
        speicher.Setze("probeliste", new Listenstand(Suche: "Person 42"));

        var cut = Gerendert();

        var zeilen = cut.FindAll("tbody tr").Select(z => z.TextContent);
        Assert.That(zeilen.Count(), Is.EqualTo(1));
        Assert.That(zeilen.Single(), Does.Contain("Person 42"));
    }

    [Test]
    public void Ohne_gemerkten_Stand_beginnt_die_Liste_am_Anfang()
    {
        var cut = Gerendert();

        Assert.That(cut.Find("input[type=search]").GetAttribute("value"), Is.Empty);
        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(25), "erste Seite, 25 Zeilen");
    }

    /// Die Seite ist das, was der Nutzer ausdrücklich genannt hat ("auch beim Paging").
    [Test]
    public void Die_Seite_wird_wiederhergestellt()
    {
        speicher.Setze("probeliste", new Listenstand(Seite: 2));

        var cut = Gerendert();

        var zeilen = cut.FindAll("tbody tr").Select(z => z.TextContent).ToList();
        Assert.That(zeilen, Has.Count.EqualTo(10), "dritte Seite: 60 Zeilen, 25 je Seite");
        Assert.That(zeilen[0], Does.Contain("Person 51"));
    }

    /// **Der Fall, der in freier Wildbahn versagte** (Nutzer am 2026-09-19): "Wenn ich auf
    /// Seite 2 bin, einen Datensatz bearbeite und dann auf zurueck zur Liste klicke, lande
    /// ich wieder auf der ersten Seite."
    ///
    /// Das Wiederherstellen war getestet, das Merken der Suche auch - nur das Merken der
    /// SEITE nicht. Und genau das fiel aus: Ein Seitenwechsel passiert innerhalb des
    /// MudTable und rendert die aeussere Tabelle nicht neu, also lief deren
    /// OnAfterRenderAsync nicht und der Stand blieb auf Seite 0 stehen. Geklickt wird
    /// deshalb der Blaetterknopf, den auch der Benutzer trifft - ein direkter Aufruf von
    /// NavigateTo umginge genau den Weg, der kaputt war.
    [Test]
    public void Ein_Seitenwechsel_wird_gemerkt()
    {
        var cut = Gerendert();

        cut.Find("div.mud-table-pagination button[aria-label='Next page']").Click();

        cut.WaitForAssertion(() =>
            Assert.That(speicher.Lade("probeliste").Result.Seite, Is.EqualTo(1)));
    }

    /// Dieselbe Falle eine Ebene weiter: "Zeilen pro Seite" liegt ebenfalls im MudTable.
    /// Der Wert wurde von Anfang an GESPEICHERT, aber nie wiederhergestellt - die Tabelle
    /// stand fest auf 25. Wer auf 50 stellt, will nicht bei 25 wiederkommen.
    [Test]
    public void Die_gemerkte_Zeilenzahl_je_Seite_wird_wiederhergestellt()
    {
        speicher.Setze("probeliste", new Listenstand(ProSeite: 50));

        var cut = Gerendert();

        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(50));
    }

    /// Ein unsinniger Wert im Sitzungsspeicher (Rest einer frueheren Fassung, von Hand
    /// veraendert) darf die Liste nicht umreissen - dann gilt die Vorgabe.
    [Test]
    public void Eine_unbekannte_Zeilenzahl_faellt_auf_die_Vorgabe_zurueck()
    {
        speicher.Setze("probeliste", new Listenstand(ProSeite: 7));

        var cut = Gerendert();

        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(25));
    }

    /// **Der Speicher antwortet erst NACH dem ersten Rendern** - so wie im Browser, wo der
    /// sessionStorage ueber JS-Interop laeuft. Blazor rendert die Komponente an diesem
    /// `await` bereits einmal, und bis dahin ist der Stand leer.
    ///
    /// Hier lag der zweite, eigenstaendige Fehler zum Nutzerbefund vom 2026-09-19: Das
    /// Merken war repariert, das Wiederherstellen fiel trotzdem aus. Alle Tests standen
    /// gruen, weil der Fake bis dahin synchron antwortete - der Unterschied zwischen
    /// Test und Browser WAR der Fehler.
    [Test]
    public void Die_Seite_gilt_auch_wenn_der_Speicher_erst_spaeter_antwortet()
    {
        speicher.Setze("probeliste", new Listenstand(Seite: 2));
        speicher.Verzoegert = true;

        var cut = Gerendert();
        speicher.Freigeben();

        cut.WaitForAssertion(() =>
            Assert.That(cut.FindAll("tbody tr")[0].TextContent, Does.Contain("Person 51")));
    }

    /// Dieselbe Falle traf die SORTIERUNG, und zwar unbemerkt: `InitialDirection` liest
    /// MudTable nur beim ersten Aufbau. Geschah der ohne Stand, war die gemerkte
    /// Sortierung wirkungslos - im Browser nachgemessen, vom Nutzer nie gemeldet.
    [Test]
    public void Die_Sortierung_gilt_auch_wenn_der_Speicher_erst_spaeter_antwortet()
    {
        speicher.Setze("probeliste", new Listenstand(Sortierspalte: "Name", Absteigend: true));
        speicher.Verzoegert = true;

        var cut = Gerendert();
        speicher.Freigeben();

        cut.WaitForAssertion(() =>
            Assert.That(cut.FindAll("tbody tr")[0].TextContent, Does.Contain("Person 60")));
    }

    [Test]
    public void Eine_Eingabe_ins_Suchfeld_wird_gemerkt()
    {
        var cut = Gerendert();

        cut.Find("input[type=search]").Input("Person 07");

        cut.WaitForAssertion(() =>
            Assert.That(speicher.Lade("probeliste").Result.Suche, Is.EqualTo("Person 07")));
    }

    /// Die Vorauswahl kennt nur die Seite - die Tabelle reicht sie durch.
    [Test]
    public void Die_Vorauswahl_wird_gemerkt_und_zurueckgemeldet()
    {
        speicher.Setze("probeliste", new Listenstand(Vorauswahl: "Passive"));
        string? gemeldet = null;

        Gerendert(vorauswahl: "Aktive",
                  zurueck: EventCallback.Factory.Create<string?>(this, w => gemeldet = w));

        Assert.That(gemeldet, Is.EqualTo("Passive"));
    }

    /// Jede Liste für sich: Ein Suchtext bei den Mitgliedern darf nicht im Notenarchiv
    /// auftauchen.
    [Test]
    public void Zwei_Listen_stoeren_einander_nicht()
    {
        speicher.Setze("probeliste", new Listenstand(Suche: "Person 42"));
        speicher.Setze("andereliste", new Listenstand(Suche: "etwas ganz anderes"));

        var cut = Gerendert();

        Assert.That(cut.Find("input[type=search]").GetAttribute("value"), Is.EqualTo("Person 42"));
    }
}
