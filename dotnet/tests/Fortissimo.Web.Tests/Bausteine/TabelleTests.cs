using System.Reflection;
using Bunit;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace Fortissimo.Web.Tests.Bausteine;

/// Die Tabelle traegt vier der verbindlichen Oberflaechenregeln: durchsuchbar, nach jeder
/// Spalte sortierbar, Spaltenauswahl im Browserspeicher, keine umgebrochenen Inhalte.
/// Jede Regel bekommt hier ihren Test - sie gilt danach fuer 34 weitere Seiten.
///
/// `FixtureLifeCycle(InstancePerTestCase)`: NUnit haelt sonst eine einzige Instanz fuer
/// die ganze Klasse vor, aber `BunitContext` sperrt seine Services nach dem ersten Render
/// - ohne diese Zeile wirft jedes `[SetUp]` ab dem zweiten Test (siehe bUnit-Doku zu
/// NUnit-Testklassen).
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class TabelleTests : BunitContext
{
    private sealed record Mitglied(string Nachname, string Register);
    private sealed record Zeitzeile(string Anzeige, string Schluessel);
    private sealed record Zahlzeile(string Anzeige, int Zahl);

    /// Eine namenlose Zeile fuer die zwei Parameter, die Teilplan 4d angehaengt hat
    /// (`ZeilenKlasse`, `OhneBlaettern`): Beide haengen nicht am Inhalt, sondern an der
    /// Zeilenzahl bzw. an einer Bedingung darauf - ein eigener Satz mit frei waehlbarer
    /// Laenge ist dafuer handlicher als die drei festen Mitglieder oben.
    private sealed record Zeile(string Name);

    private static readonly List<Mitglied> Drei =
    [
        new("Zeiler", "Trommel"), new("Ahrens", "Flöte"), new("Möller", "Trommel"),
    ];

    private SpaltenspeicherFake speicher = null!;
    private ReihenfolgespeicherFake reihenfolge = null!;

    [SetUp]
    public void Setup()
    {
        speicher = new SpaltenspeicherFake();
        Services.AddMudServices();
        Services.AddScoped<Ladeanzeige>();
        Services.AddSingleton<ISpaltenspeicher>(speicher);
        reihenfolge = new ReihenfolgespeicherFake();
        Services.AddSingleton<IReihenfolgespeicher>(reihenfolge);
        // Seit dem Listenstand (2026-09-19) zieht die Tabelle einen dritten Speicher. Diese
        // Klasse erbt nicht von SeitenTestBasis, wo die Fakes sonst stehen - sie richtet
        // ihre Dienste selbst ein und muss deshalb auch diesen kennen.
        Services.AddSingleton<IListenstandspeicher>(new ListenstandspeicherFake());
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<Tabelle<Mitglied>> Gerendert(string speicherId = "test") =>
        Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, speicherId)
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten,
            [
                new Spalte<Mitglied>("Nachname", m => m.Nachname),
                new Spalte<Mitglied>("Register", m => m.Register),
            ]));

    /// Der Gegenpart zu `Gerendert()` fuer die Tests der Teilplan-4d-Parameter: beliebig
    /// viele Zeilen und ein Zugriff auf die uebrigen Parameter. Eine eigene SpeicherId je
    /// Aufruf, damit zwei Tabellen im selben Test (die Gegenprobe in
    /// `Ohne_Blaettern_stehen_alle_Zeilen_im_DOM`) sich nicht denselben Spaltenstand teilen.
    private IRenderedComponent<Tabelle<Zeile>> Gerendert(int zeilen,
        Action<ComponentParameterCollectionBuilder<Tabelle<Zeile>>>? weiter = null)
    {
        List<Zeile> items = [.. Enumerable.Range(1, zeilen).Select(i => new Zeile($"Zeile {i}"))];
        return Render<Tabelle<Zeile>>(p =>
        {
            p.Add(t => t.SpeicherId, $"zeilen-{zeilen}-{Guid.NewGuid()}")
                .Add(t => t.Items, items)
                .Add(t => t.Spalten, [new Spalte<Zeile>("Name", z => z.Name)]);
            weiter?.Invoke(p);
        });
    }

    [Test]
    public void Zeigt_alle_Zeilen()
    {
        var tabelle = Gerendert();
        Assert.That(tabelle.FindAll("tbody tr"), Has.Count.EqualTo(3));
    }

    /// Die Suche greift ueber alle sichtbaren Spalten, nicht nur ueber die erste.
    [Test]
    public void Sucht_ueber_alle_Spalten()
    {
        var tabelle = Gerendert();
        tabelle.Find("input[type=search]").Input("Flöte");
        Assert.That(tabelle.FindAll("tbody tr"), Has.Count.EqualTo(1));
        Assert.That(tabelle.Find("tbody tr").TextContent, Does.Contain("Ahrens"));
    }

    /// Gross- und Kleinschreibung darf keine Rolle spielen - wer "möller" tippt, sucht Möller.
    [Test]
    public void Sucht_ohne_Ruecksicht_auf_Gross_und_Kleinschreibung()
    {
        var tabelle = Gerendert();
        tabelle.Find("input[type=search]").Input("möLLer");
        Assert.That(tabelle.FindAll("tbody tr"), Has.Count.EqualTo(1));
    }

    /// Sortiert wird auf den geladenen Daten, deshalb muss jede Spalte gehen - auch eine
    /// ohne Index im Hintergrund.
    [Test]
    public void Sortiert_nach_jeder_Spalte()
    {
        var tabelle = Gerendert();
        tabelle.FindAll("th button")[1].Click();     // Register aufsteigend
        var werte = tabelle.FindAll("tbody tr td:nth-child(2)").Select(z => z.TextContent).ToList();
        Assert.That(werte, Is.EqualTo(new[] { "Flöte", "Trommel", "Trommel" }));
    }

    /// Deutsche Umlaute muessen einsortiert werden, nicht hinten angehaengt: In ordinaler
    /// Sortierung staende Moeller hinter Zeiler.
    [Test]
    public void Sortiert_Umlaute_nach_deutschen_Regeln()
    {
        var tabelle = Gerendert();
        tabelle.FindAll("th button")[0].Click();
        var werte = tabelle.FindAll("tbody tr td:nth-child(1)").Select(z => z.TextContent).ToList();
        Assert.That(werte, Is.EqualTo(new[] { "Ahrens", "Möller", "Zeiler" }));
    }

    /// Kein Umbruch: Ein langer Wert wird gekuerzt, nicht auf zwei Zeilen verteilt.
    [Test]
    public void Bricht_Spalteninhalte_nicht_um()
    {
        var tabelle = Gerendert();
        Assert.That(tabelle.Find("tbody td").ClassList, Does.Contain("fs-nowrap"));
    }

    /// Ohne uebergebene Auswahl gibt es keine Kontrollkaestchen - die Mehrfachauswahl ist
    /// eine Zutat, keine Grundeigenschaft jeder Tabelle.
    [Test]
    public void Zeigt_ohne_Auswahl_keine_Kontrollkaestchen()
    {
        Assert.That(Gerendert().FindAll("tbody input[type=checkbox]"), Is.Empty);
    }

    /// Mit Auswahl schon - und ein Haken meldet die gewaehlte Zeile zurueck. Das braucht
    /// die Empfaengerauswahl in Aufgabe 6.
    [Test]
    public void Meldet_die_gewaehlte_Zeile_zurueck()
    {
        HashSet<Mitglied> gewaehlt = [];
        var tabelle = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "auswahl")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten, [new Spalte<Mitglied>("Nachname", m => m.Nachname)])
            .Add(t => t.Auswahl, gewaehlt)
            .Add(t => t.AuswahlChanged, neu => gewaehlt = neu));

        tabelle.FindAll("tbody input[type=checkbox]")[0].Change(true);

        Assert.That(gewaehlt.Select(m => m.Nachname), Is.EqualTo(new[] { "Zeiler" }));
    }

    /// Eine ausgeblendete Spalte darf nicht filtern - sonst verschwinden Zeilen aus einem
    /// Grund, den niemand sehen kann.
    ///
    /// `tr.mud-table-row` statt `tr`: Seit dem Satz "Keine Treffer" (Punkt 0a) steht in
    /// einer leer gefilterten Tabelle EINE Zeile im tbody, die den Satz traegt - sie ist
    /// keine Datenzeile und traegt die Klasse nicht.
    [Test]
    public async Task Sucht_nicht_ueber_ausgeblendete_Spalten()
    {
        await speicher.Speichere("test", new SpaltenStand(["Register"], []));

        var tabelle = Gerendert();
        tabelle.Find("input[type=search]").Input("Flöte");

        Assert.That(tabelle.FindAll("tbody tr.mud-table-row"), Is.Empty);
    }

    /// WICHTIG 3 der Abschlusspruefung: Ohne `PagerContent` rendert `MudTable` jede Zeile
    /// ins DOM - unauffaellig bei den 59 Eintraegen des Mitgliederverzeichnisses, aber
    /// Plan 4 bedient dieselbe Tabelle mit 1259 Terminen. 25 Zeilen je Seite, dieselbe
    /// Voreinstellung wie die abzuloesende Oberflaeche (frontend/src/components/Grid.tsx).
    [Test]
    public void Blaettert_ab_mehr_als_25_Zeilen()
    {
        var viele = Enumerable.Range(1, 30).Select(i => new Mitglied($"Nachname{i:D2}", "Trommel")).ToList();
        var tabelle = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "blaettern")
            .Add(t => t.Items, viele)
            .Add(t => t.Spalten, [new Spalte<Mitglied>("Nachname", m => m.Nachname)]));

        Assert.That(tabelle.FindAll("tbody tr"), Has.Count.EqualTo(25));
        Assert.That(tabelle.FindAll(".mud-table-pagination"), Is.Not.Empty);
    }

    /// WICHTIG 2 der Abschlusspruefung: `StandardVerborgen` war bis hierher vollstaendig
    /// ungeprueft. Erster Teil der Zusage: Beim allerersten Besuch (nichts im Speicher)
    /// gelten die Vorgaben der Seite.
    [Test]
    public void Blendet_eine_standardverborgene_Spalte_beim_ersten_Besuch_aus()
    {
        var tabelle = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "standardverborgen")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten,
            [
                new Spalte<Mitglied>("Nachname", m => m.Nachname),
                new Spalte<Mitglied>("Register", m => m.Register, StandardVerborgen: true),
            ]));

        Assert.That(tabelle.FindAll("th").Select(t => t.TextContent.Trim()), Is.EqualTo(new[] { "Nachname" }));
    }

    /// Zweiter Teil der Zusage: Blendet der Benutzer die Spalte ausdruecklich wieder ein,
    /// darf sie nach einem erneuten Laden nicht wieder verschwinden - vorher (ohne
    /// `SpaltenStand.Angepasst`) waren "nie gespeichert" und "gespeichert, aber zufaellig
    /// leer" ununterscheidbar, und genau das passierte hier.
    ///
    /// `Umschalten` per Reflexion statt per Klick durch `MudMenu`/`MudPopoverProvider`:
    /// Unter Pruefung steht die Persistenz in `SpaltenStand`, nicht die Menuefuehrung -
    /// `Umschalten` ist exakt die Methode, die das Kontrollkaestchen im Kopf ueber
    /// `ValueChanged` aufruft (siehe Tabelle.razor), ein zweiter, teurerer Aufbau der
    /// MudBlazor-Popover-Infrastruktur traegt fuer dieses Verhalten nichts bei.
    [Test]
    public async Task Eine_eingeblendete_Standardspalte_bleibt_nach_erneutem_Laden_sichtbar()
    {
        Spalte<Mitglied>[] spalten =
        [
            new("Nachname", m => m.Nachname),
            new("Register", m => m.Register, StandardVerborgen: true),
        ];

        var erste = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "standardverborgen-2")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten, spalten));

        var umschalten = typeof(Tabelle<Mitglied>).GetMethod("Umschalten", BindingFlags.NonPublic | BindingFlags.Instance)!;
        await (Task)umschalten.Invoke(erste.Instance, [spalten[1]])!;

        // "Neu laden": eine zweite, unabhaengige Tabelle-Instanz gegen denselben Speicher -
        // wie ein frischer Seitenaufruf im Browser.
        var zweite = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "standardverborgen-2")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten, spalten));

        Assert.That(zweite.FindAll("th").Select(t => t.TextContent.Trim()),
            Is.EquivalentTo(new[] { "Nachname", "Register" }));
    }

    /// Drei Zeilen, absichtlich so gewaehlt, dass weder die nach Anzeige noch die nach
    /// Schluessel aufsteigend sortierte Reihenfolge mit der Einfuegereihenfolge
    /// uebereinstimmt (Korrekturrunde 1: mit nur zwei Zeilen traf die nach Anzeige
    /// sortierte Reihenfolge zufaellig die Einfuegereihenfolge - ein entarteter
    /// Vergleicher, der alle Zeilen als gleich behandelt, haette unter einer stabilen
    /// Sortierung die Einfuegereihenfolge belassen und waere so unbemerkt geblieben).
    /// Einfuegereihenfolge: 15.06., 01.12., 31.01. - nach Anzeige: 01.12., 15.06., 31.01. -
    /// nach Schluessel: 31.01., 15.06., 01.12. Alle drei Reihenfolgen sind verschieden.
    /// Erster Nutzer des Sortwerts ist die Zeitpunktspalte des Protokolls.
    private static List<Zeitzeile> Datumszeilen =>
    [
        new("15.06.2026", "2026-06-15"),
        new("01.12.2026", "2026-12-01"),
        new("31.01.2026", "2026-01-31"),
    ];

    [Test]
    public void Sortiert_nach_dem_eigenen_Sortwert_statt_nach_der_Anzeige()
    {
        var tabelle = Render<Tabelle<Zeitzeile>>(p => p
            .Add(t => t.SpeicherId, "sortwert")
            .Add(t => t.Items, Datumszeilen)
            .Add(t => t.Spalten, [new Spalte<Zeitzeile>("Datum", z => z.Anzeige, Sortwert: z => z.Schluessel)]));

        tabelle.FindAll("th button")[0].Click();

        Assert.That(tabelle.FindAll("tbody tr td:nth-child(1)").Select(z => z.TextContent),
            Is.EqualTo(new[] { "31.01.2026", "15.06.2026", "01.12.2026" }));
    }

    /// Die Gegenprobe: Ohne eigenen Sortwert bleibt die Anzeige der Schluessel - die
    /// Erweiterung darf das Verhalten der uebrigen 33 Seiten nicht stillschweigend aendern.
    /// Beide Tests laufen auf denselben drei Zeilen und erwarten verschiedene, von der
    /// Einfuegereihenfolge verschiedene Reihenfolgen; ein Test, der in beide Richtungen
    /// gruen waere (oder der schon bei einem entarteten Vergleicher gruen bliebe), hat
    /// hier nichts gezeigt.
    [Test]
    public void Ohne_Sortwert_sortiert_weiterhin_die_Anzeige()
    {
        var tabelle = Render<Tabelle<Zeitzeile>>(p => p
            .Add(t => t.SpeicherId, "ohne-sortwert")
            .Add(t => t.Items, Datumszeilen)
            .Add(t => t.Spalten, [new Spalte<Zeitzeile>("Datum", z => z.Anzeige)]));

        tabelle.FindAll("th button")[0].Click();

        Assert.That(tabelle.FindAll("tbody tr td:nth-child(1)").Select(z => z.TextContent),
            Is.EqualTo(new[] { "01.12.2026", "15.06.2026", "31.01.2026" }));
    }

    /// Der Schalter fuer Seiten, auf denen der Server besser sucht als der Browser: Die
    /// Tabelle laesst ihr eigenes Suchfeld weg, damit nicht zwei uebereinanderstehen.
    /// Beide Varianten in einem Test, damit er in die falsche Richtung kippt, sobald der
    /// Schalter nichts mehr tut.
    [Test]
    public void OhneSuchfeld_laesst_das_eigene_Suchfeld_weg()
    {
        Assert.That(Gerendert().FindAll("input[type=search]"), Has.Count.EqualTo(1));

        var ohne = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "ohne-suche")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten, [new Spalte<Mitglied>("Nachname", m => m.Nachname)])
            .Add(t => t.OhneSuchfeld, true));

        Assert.That(ohne.FindAll("input[type=search]"), Is.Empty);
        Assert.That(ohne.FindAll("tbody tr"), Has.Count.EqualTo(3), "Ohne Suchfeld darf nichts gefiltert werden.");
    }

    /// Die Spaltenauswahl bleibt: Sie ist von der Suche unabhaengig, und ohne sie kaeme man
    /// auf der Protokollseite nicht mehr an die Spalte "Details".
    [Test]
    public void OhneSuchfeld_bleibt_die_Spaltenauswahl()
    {
        var ohne = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "ohne-suche-spalten")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten, [new Spalte<Mitglied>("Nachname", m => m.Nachname)])
            .Add(t => t.OhneSuchfeld, true));

        Assert.That(ohne.FindAll("button[aria-label='Spalten auswählen']"), Has.Count.EqualTo(1));
    }

    /// Die erste Zahlenspalte (Sortierung, Preis, Wochentag) kommt mit Teilplan 4b. Nach der
    /// Anzeige sortiert stuende "10" vor "9", nach der Zahl dahinter - genau der Fall, den
    /// ein auf Zeichenketten festgelegter Sortwert nicht loesen kann.
    private static List<Zahlzeile> Zahlenzeilen =>
    [
        new("10", 10), new("9", 9), new("100", 100),
    ];

    [Test]
    public void Sortiert_Zahlenspalten_numerisch()
    {
        var tabelle = Render<Tabelle<Zahlzeile>>(p => p
            .Add(t => t.SpeicherId, "zahl-sortwert")
            .Add(t => t.Items, Zahlenzeilen)
            .Add(t => t.Spalten, [new Spalte<Zahlzeile>("Sortierung", z => z.Anzeige, Sortwert: z => z.Zahl)]));

        tabelle.FindAll("th button")[0].Click();

        Assert.That(tabelle.FindAll("tbody tr td:nth-child(1)").Select(z => z.TextContent),
            Is.EqualTo(new[] { "9", "10", "100" }));
    }

    /// Gegenprobe auf denselben drei Zeilen: ohne Sortwert bleibt die Zeichenkette der
    /// Schluessel, und "10" steht vor "9". Waere der Test oben strukturell immer gruen,
    /// muesste dieser hier dieselbe Reihenfolge liefern - er tut es nicht.
    [Test]
    public void Ohne_Sortwert_sortiert_eine_Zahlenspalte_als_Zeichenkette()
    {
        var tabelle = Render<Tabelle<Zahlzeile>>(p => p
            .Add(t => t.SpeicherId, "zahl-ohne-sortwert")
            .Add(t => t.Items, Zahlenzeilen)
            .Add(t => t.Spalten, [new Spalte<Zahlzeile>("Sortierung", z => z.Anzeige)]));

        tabelle.FindAll("th button")[0].Click();

        Assert.That(tabelle.FindAll("tbody tr td:nth-child(1)").Select(z => z.TextContent),
            Is.EqualTo(new[] { "10", "100", "9" }));
    }

    /// Ein leeres Feld (nullable Spalte wie Probenreihe.Wochentag) darf die Sortierung nicht
    /// umwerfen: null steht vorn, nicht irgendwo.
    [Test]
    public void Leere_Sortwerte_stehen_vorn()
    {
        var tabelle = Render<Tabelle<Zahlzeile>>(p => p
            .Add(t => t.SpeicherId, "zahl-null-sortwert")
            .Add(t => t.Items, new List<Zahlzeile> { new("zwei", 2), new("leer", 0), new("eins", 1) })
            .Add(t => t.Spalten,
            [
                new Spalte<Zahlzeile>("Wochentag", z => z.Anzeige,
                    Sortwert: z => z.Zahl == 0 ? null : z.Zahl),
            ]));

        tabelle.FindAll("th button")[0].Click();

        Assert.That(tabelle.FindAll("tbody tr td:nth-child(1)").Select(z => z.TextContent),
            Is.EqualTo(new[] { "leer", "eins", "zwei" }));
    }

    /// Die gemerkte Reihenfolge ist die des Benutzers - gefiltert und sortiert, nicht die
    /// Eingabereihenfolge. Sonst blaetterte die Detailseite in einer Liste, die so nie auf
    /// dem Schirm stand.
    [Test]
    public void Merkt_sich_die_gefilterte_und_sortierte_Reihenfolge()
    {
        var zeilen = new List<Zahlzeile> { new("Zeiler", 3), new("Ahrens", 1), new("Möller", 2) };
        var cut = Render<Tabelle<Zahlzeile>>(p => p
            .Add(t => t.SpeicherId, "zahlen")
            .Add(t => t.Items, zeilen)
            .Add(t => t.Spalten, new List<Spalte<Zahlzeile>> { new("Name", z => z.Anzeige) })
            .Add(t => t.Kennung, (Func<Zahlzeile, int>)(z => z.Zahl)));

        cut.WaitForState(() => reihenfolge.Stand.ContainsKey("zahlen"));
        Assert.That(reihenfolge.Stand["zahlen"], Is.EqualTo(new[] { 3, 1, 2 }),
            "Ohne Suche und ohne Sortierung ist es die Reihenfolge der Liste.");

        // Der Teil, den der Test bis zur Nachpruefung von 4c nur im Namen trug: Ein
        // Sortierklick aendert Zustand INNERHALB des MudTable und rendert allein dieses neu -
        // ohne den Rueckruf am Sortierknopf (Tabelle.razor) liefe `OnAfterRenderAsync` der
        // aeusseren Komponente dabei gar nicht, und gemerkt bliebe 3,1,2.
        cut.FindAll("th button")[0].Click();

        cut.WaitForState(() => reihenfolge.Stand["zahlen"].SequenceEqual(new[] { 1, 2, 3 }));
        Assert.That(cut.FindAll("tbody tr td:nth-child(1)").Select(z => z.TextContent),
            Is.EqualTo(new[] { "Ahrens", "Möller", "Zeiler" }),
            "Gegenprobe: gemerkt ist genau das, was auf dem Schirm steht.");

        cut.Find("input[type=search]").Input("er");

        cut.WaitForState(() => reihenfolge.Stand["zahlen"].Count == 2);
        Assert.That(reihenfolge.Stand["zahlen"], Is.EqualTo(new[] { 2, 3 }),
            "Ahrens faellt aus der Suche - gemerkt bleibt die SORTIERTE Reihenfolge der uebrigen "
            + "(ungefiltert und unsortiert waere es 3,2).");
    }

    /// Ohne `Kennung` schreibt die Tabelle nichts: Eine Liste ohne Detailseite hat nichts zu
    /// blaettern, und ein Eintrag im Browserspeicher waere blosser Abfall.
    [Test]
    public void Ohne_Kennung_merkt_sich_die_Tabelle_nichts()
    {
        Gerendert();

        Assert.That(reihenfolge.Stand, Is.Empty);
    }

    private sealed record Stueck(string Titel, string? Verlag);

    private static readonly List<Stueck> ZweiStuecke =
    [
        new("Alte Kameraden", "Musikverlag Rundel"), new("Böhmischer Traum", "Halter"),
    ];

    /// `ImmerSuchen` ist die ausdrueckliche Ausnahme von "eine ausgeblendete Spalte darf
    /// nicht filtern" - fuer Spalten, ueber die die Vorlage ohne Ruecksicht auf die
    /// Sichtbarkeit sucht (musikstuecke/page.tsx:122: Verlag und Arrangeur sind dort
    /// standardVerborgen und trotzdem durchsuchbar).
    [Test]
    public void Eine_verborgene_Spalte_mit_ImmerSuchen_findet_die_Zeile()
    {
        var tabelle = Render<Tabelle<Stueck>>(p => p
            .Add(t => t.SpeicherId, "immersuchen")
            .Add(t => t.Items, ZweiStuecke)
            .Add(t => t.Spalten,
            [
                new Spalte<Stueck>("Titel", s => s.Titel),
                new Spalte<Stueck>("Verlag", s => s.Verlag ?? "", StandardVerborgen: true, ImmerSuchen: true),
            ]));

        // Die Spalte ist wirklich verborgen - sonst prueft der Test nichts.
        Assert.That(tabelle.FindAll("th").Select(t => t.TextContent.Trim()), Is.EqualTo(new[] { "Titel" }));

        tabelle.Find("input[type=search]").Input("Rundel");

        Assert.That(tabelle.FindAll("tbody tr"), Has.Count.EqualTo(1));
        Assert.That(tabelle.Find("tbody tr").TextContent, Does.Contain("Alte Kameraden"));
    }

    /// Der Gegentest, ohne den der obige nichts belegt: OHNE die Kennzeichnung bleibt es
    /// bei der Regel. `Sucht_nicht_ueber_ausgeblendete_Spalten` weiter oben prueft dasselbe
    /// ueber den gespeicherten Stand; dieser hier prueft es ueber `StandardVerborgen`, also
    /// genau ueber den Weg, den `/musikstuecke` geht.
    [Test]
    public void Eine_verborgene_Spalte_ohne_ImmerSuchen_filtert_weiterhin_nicht()
    {
        var tabelle = Render<Tabelle<Stueck>>(p => p
            .Add(t => t.SpeicherId, "immersuchen-gegenprobe")
            .Add(t => t.Items, ZweiStuecke)
            .Add(t => t.Spalten,
            [
                new Spalte<Stueck>("Titel", s => s.Titel),
                new Spalte<Stueck>("Verlag", s => s.Verlag ?? "", StandardVerborgen: true),
            ]));

        tabelle.Find("input[type=search]").Input("Rundel");

        // `tr.mud-table-row`: siehe Sucht_nicht_ueber_ausgeblendete_Spalten - die Zeile mit
        // dem Satz "Keine Treffer" ist keine Datenzeile.
        Assert.That(tabelle.FindAll("tbody tr.mud-table-row"), Is.Empty);
    }

    private sealed record Anwesenheitszeile(string Name, bool Anwesend);

    /// Eine Spalte darf ein Bedienelement tragen (die Zusagenliste braucht das) - aber die
    /// Suche, die Sortierung und der Ausdruck laufen weiterhin ueber `Text`. Sonst suchte
    /// man im Markup statt im Inhalt.
    [Test]
    public void Eine_Spalte_mit_eigenem_Inhalt_bleibt_ueber_Text_durchsuchbar()
    {
        var geklickt = "";
        var cut = Render<Tabelle<Anwesenheitszeile>>(p => p
            .Add(t => t.SpeicherId, "anwesenheit")
            .Add(t => t.Items, new List<Anwesenheitszeile> { new("Ahrens", true), new("Zeiler", false) })
            .Add(t => t.Spalten, new List<Spalte<Anwesenheitszeile>>
            {
                new("Name", z => z.Name),
                new("Anwesend", z => z.Anwesend ? "Ja" : "Nein")
                {
                    Inhalt = z => builder =>
                    {
                        builder.OpenElement(0, "button");
                        builder.AddAttribute(1, "type", "button");
                        builder.AddAttribute(2, "class", "fs-probe");
                        builder.AddAttribute(3, "onclick",
                            Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, () => geklickt = z.Name));
                        builder.AddContent(4, z.Anwesend ? "anwesend" : "fehlt");
                        builder.CloseElement();
                    },
                },
            }));

        Assert.That(cut.FindAll("button.fs-probe"), Has.Count.EqualTo(2));
        Assert.That(cut.FindAll("button.fs-probe")[0].TextContent, Is.EqualTo("anwesend"));

        cut.Find("input[type=search]").Input("Zeiler");
        Assert.That(cut.FindAll("tbody tr"), Has.Count.EqualTo(1), "Text speist weiterhin die Suche.");

        cut.Find("button.fs-probe").Click();
        Assert.That(geklickt, Is.EqualTo("Zeiler"));
    }

    /// Die Aktionsspalte ist KEINE Spalte (Befund S1-4). Sie gehoert weder in den Ausdruck
    /// noch in die Spaltenauswahl - sonst druckte die Zusagenliste eine leere Spalte
    /// "Loeschen" mit, und der Benutzer koennte den Loeschknopf dauerhaft ausblenden, ohne
    /// ihn je wiederzufinden. Gegenstueck zu `rowActions` in Grid.tsx:284, 313-316.
    [Test]
    public void Zeilenaktionen_stehen_hinter_den_Spalten_und_ein_Klick_kommt_an()
    {
        var geklickt = "";
        var tabelle = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "zeilenaktionen")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten, [new Spalte<Mitglied>("Nachname", m => m.Nachname)])
            .Add(t => t.Zeilenaktionen, (RenderFragment<Mitglied>)(m => builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "type", "button");
                builder.AddAttribute(2, "class", "fs-loeschprobe");
                builder.AddAttribute(3, "onclick",
                    Microsoft.AspNetCore.Components.EventCallback.Factory.Create(this, () => geklickt = m.Nachname));
                builder.AddContent(4, "Löschen");
                builder.CloseElement();
            })));

        Assert.Multiple(() =>
        {
            // Eine Zelle mehr als sichtbare Spalten, und eine LEERE Kopfzelle dazu.
            Assert.That(tabelle.FindAll("tbody tr")[0].QuerySelectorAll("td"), Has.Count.EqualTo(2));
            Assert.That(tabelle.FindAll("thead th"), Has.Count.EqualTo(2));
            Assert.That(tabelle.FindAll("thead th")[1].TextContent.Trim(), Is.EqualTo(""));
            Assert.That(tabelle.FindAll("button.fs-loeschprobe"), Has.Count.EqualTo(3));
        });

        tabelle.FindAll("button.fs-loeschprobe")[0].Click();
        Assert.That(geklickt, Is.EqualTo("Zeiler"));
    }

    /// Eine Zeilenaktion darf den Zeilenklick NICHT mitausloesen. Sonst hiesse es auf einer
    /// Seite mit beidem: "Löschen" anklicken, die Rueckfrage kommt hoch - und die Seite
    /// navigiert gleichzeitig weg. Die Vorlage verhindert genau das (Grid.tsx:314), die
    /// erste Fassung der MudTd nicht (gemessen: aktion=1 zeile=1).
    ///
    /// Der Test ist auswertbar: Vor der Sperre war er rot, und zwar an der zweiten
    /// Zusicherung - `aktion` stand bereits auf 1. bUnits `Click()` stellt das Ereignis
    /// also nicht nur unmittelbar zu, es steigt auch auf (nachgemessen am 2026-09-11;
    /// eine frueher notierte Gegenmessung trifft nicht zu). Die erste Zusicherung haelt
    /// fest, dass die Sperre nicht zu weit greift und den Knopf selbst lahmlegt.
    ///
    /// Die zweite Zeile darunter ist der Gegenbeweis in die andere Richtung: Ein Klick
    /// neben die Aktionszelle loest den Zeilenklick weiterhin aus.
    [Test]
    public void Eine_Zeilenaktion_loest_den_Zeilenklick_nicht_mit_aus()
    {
        var aktion = 0;
        var zeile = 0;
        var tabelle = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "messprobe")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten, [new Spalte<Mitglied>("Nachname", m => m.Nachname)])
            .Add(t => t.ZeileGewaehlt, EventCallback.Factory.Create<Mitglied>(this, _ => zeile++))
            .Add(t => t.Zeilenaktionen, (RenderFragment<Mitglied>)(m => builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "type", "button");
                builder.AddAttribute(2, "class", "fs-messknopf");
                builder.AddAttribute(3, "onclick",
                    EventCallback.Factory.Create(this, () => aktion++));
                builder.AddContent(4, "Löschen");
                builder.CloseElement();
            })));

        tabelle.FindAll("button.fs-messknopf")[0].Click();

        Assert.Multiple(() =>
        {
            Assert.That(aktion, Is.EqualTo(1), "Der Knopf selbst muss weiterhin ankommen.");
            Assert.That(zeile, Is.EqualTo(0), "Der Zeilenklick darf nicht mitfeuern.");
        });

        // Und die Zeile selbst reagiert nach wie vor.
        tabelle.FindAll("tbody td")[0].Click();
        Assert.That(zeile, Is.EqualTo(1));
    }

    /// Die Aktionszelle traegt ein festes `data-label` - die Kopfzelle ist leer, also gibt
    /// es keinen Titel zu uebernehmen, und in der Kartenansicht unterhalb Breakpoint.Sm
    /// stuende die Zelle sonst unbeschriftet (Befund B13 der Nachpruefung).
    [Test]
    public void Die_Aktionszelle_ist_auch_in_der_Kartenansicht_beschriftet()
    {
        var tabelle = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "aktionsspalte-label")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten, [new Spalte<Mitglied>("Nachname", m => m.Nachname)])
            .Add(t => t.Zeilenaktionen, (RenderFragment<Mitglied>)(m => builder => builder.AddContent(0, "Löschen"))));

        Assert.That(tabelle.FindAll("tbody td[data-label='Aktionen']"), Has.Count.EqualTo(3));
    }

    /// Der eigentliche Punkt des Umbaus, erste Haelfte: nicht in der Spaltenauswahl.
    /// Die zweite Haelfte - nicht im Ausdruck - steht in
    /// `DruckKnopfTests.Zeilenaktionen_stehen_nicht_im_Ausdruck`: Diese Klasse erbt von
    /// `BunitContext` und registriert kein `Api`, ein gesetztes `DruckTitel` rendert also
    /// den `DruckKnopf`, der sofort wirft. Wer hier nach der Druckzusage sucht, findet sie
    /// dort.
    ///
    /// SABOTAGE, gegen die die alte Fassung gruen blieb: den Loeschknopf wieder als
    /// `new("Löschen", _ => "") { Inhalt = … }` in `Spalten` legen. Dieser Test wird dann
    /// rot ("Löschen" taucht als dritter Menueeintrag auf), der Test darunter ebenfalls.
    ///
    /// Das MudMenu portalt seinen Inhalt in einen MudPopoverProvider; der wird hier
    /// eigens gerendert. Nachgemessen am 2026-09-11: Die Eintraege stehen danach als
    /// `div.mud-menu-item` im Baum, ihr Text ist der Spaltentitel.
    [Test]
    public void Zeilenaktionen_stehen_nicht_in_der_Spaltenauswahl()
    {
        var klappliste = Render<MudBlazor.MudPopoverProvider>();
        var tabelle = Render<Tabelle<Mitglied>>(p => p
            .Add(t => t.SpeicherId, "zeilenaktionen-auswahl")
            .Add(t => t.Items, Drei)
            .Add(t => t.Spalten,
            [
                new Spalte<Mitglied>("Nachname", m => m.Nachname),
                new Spalte<Mitglied>("Register", m => m.Register),
            ])
            .Add(t => t.Zeilenaktionen, (RenderFragment<Mitglied>)(m => builder => builder.AddContent(0, "Löschen"))));

        tabelle.Find("button[aria-label='Spalten auswählen']").Click();

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-menu-item").Count > 0);
        Assert.That(klappliste.FindAll("div.mud-menu-item").Select(e => e.TextContent.Trim()),
            Is.EqualTo(new[] { "Nachname", "Register" }));
    }

    /// Eine Klasse je Zeile, ueber MudTable.RowClassFunc. Erster Nutzer ist die
    /// Zusagenliste am Termin, die Abgesagte daempft und Zugesagte gruen hinterlegt -
    /// dort ist die Zeilenfarbe die einzige Traegerin beim Ueberfliegen.
    [Test]
    public void Eine_Zeile_kann_eine_eigene_Klasse_tragen()
    {
        var cut = Gerendert(zeilen: 3, p => p
            .Add(x => x.ZeilenKlasse, (Zeile z) => z.Name == "Zeile 2" ? "fs-probe" : null));

        Assert.That(cut.FindAll("tr.fs-probe"), Has.Count.EqualTo(1));
        Assert.That(cut.Find("tr.fs-probe").TextContent, Does.Contain("Zeile 2"));
    }

    /// ABWESENHEITSZUSICHERUNG - vor der Umsetzung schon gruen. SABOTAGE PFLICHT:
    /// `RowClassFunc` fest auf "fs-probe" verdrahten -> dieser Test muss rot werden.
    [Test]
    public void Ohne_ZeilenKlasse_traegt_keine_Zeile_eine_Zusatzklasse()
    {
        var cut = Gerendert(zeilen: 3);

        Assert.That(cut.FindAll("tr.fs-probe"), Is.Empty);
    }

    /// **Ohne Blaetterung stehen ALLE Zeilen im DOM.** Gemessen am 2026-09-12 mit 105
    /// Zeilen: mit Blaetterung 25, ohne 105. Und die Gegenprobe im selben Test - ohne
    /// den Parameter bleibt es bei 25, die Vorgabe aendert sich nicht.
    [Test]
    public void Ohne_Blaettern_stehen_alle_Zeilen_im_DOM()
    {
        Assert.That(Gerendert(zeilen: 105).FindAll("tbody tr"), Has.Count.EqualTo(25));

        var alle = Gerendert(zeilen: 105, p => p.Add(x => x.OhneBlaettern, true));

        Assert.That(alle.FindAll("tbody tr"), Has.Count.EqualTo(105));
        // NICHT ueber `div.mud-table-pagination` pruefen: Das Element bleibt im DOM, auch
        // ohne Pager - nur leer (am 2026-09-12 gemessen: knoepfe=0, Textinhalt leer).
        Assert.That(alle.FindAll("div.mud-table-pagination button"), Is.Empty);
        Assert.That(Gerendert(zeilen: 105).FindAll("div.mud-table-pagination button"),
            Is.Not.Empty);
    }


    /// **Punkt 0a des Plans, in der Handpruefung von 4d bestaetigt.** `Ladezustand.Leer`
    /// haengt an der UNGEFILTERTEN Liste - wer sucht und nichts findet, sah einen leeren
    /// tbody und sonst nichts (gemessen: nur "0-0 von 0" im Blaetterwerk). Der Satz gehoert
    /// in den Baustein, nicht auf 34 Seiten einzeln.
    /// SABOTAGE: In `Tabelle.razor` den `NoRecordsContent`-Block streichen -> rot.
    [Test]
    public void Eine_Suche_ohne_Treffer_sagt_es()
    {
        var cut = Gerendert();

        cut.Find("input[type=search]").Input("Kein solcher Name");

        Assert.That(cut.FindAll("tbody tr.mud-table-row"), Is.Empty);
        Assert.That(cut.Find(".fs-keine-treffer").TextContent.Trim(),
            Is.EqualTo("Keine Treffer für „Kein solcher Name“."));
    }

    /// Die Gegenprobe: Solange die Suche etwas findet, steht der Satz nicht da - sonst
    /// haette man ihn mit jedem Rendern unter der Tabelle stehen.
    [Test]
    public void Eine_Suche_mit_Treffern_zeigt_den_Satz_nicht()
    {
        var cut = Gerendert();

        cut.Find("input[type=search]").Input("Ahrens");

        Assert.That(cut.FindAll("tbody tr.mud-table-row"), Has.Count.EqualTo(1));
        Assert.That(cut.FindAll(".fs-keine-treffer"), Is.Empty);
    }

    /// Und die Abgrenzung, auf die es fachlich ankommt: Eine LEERE Liste ist kein
    /// Suchergebnis. Dort gehoert weiterhin der `LeerText` der Seite hin ("Noch keine
    /// Kunden angelegt.") - der neue Satz waere dort schlicht falsch und wuerde dem
    /// Benutzer eine Suche unterstellen, die er nicht gemacht hat.
    [Test]
    public void Eine_leere_Liste_bekommt_den_Satz_nicht()
    {
        var cut = Gerendert(zeilen: 0);

        Assert.That(cut.FindAll("tbody tr.mud-table-row"), Is.Empty);
        Assert.That(cut.FindAll(".fs-keine-treffer"), Is.Empty);
    }
}
