using Bunit;
using Fortissimo.Web.Bausteine;
using MudBlazor;

namespace Fortissimo.Web.Tests.Bausteine;

/// Das Auswahlfeld hat drei Aufgaben: den Text zum gesetzten Wert zeigen, nach Eingabe
/// filtern und die gewaehlte Id zurueckmelden - inklusive des ausdruecklichen null beim
/// Leeren. Alle drei werden hier geprueft, und seit Teilplan 4c ueber das Aufklappmenue
/// selbst: Ein eigenstaendig gerendertes MudPopoverProvider sieht die Popover der
/// Schwesterkomponente, weil MudBlazor sie ueber einen DI-Dienst einsammelt und nicht ueber
/// einen Cascading-Wert. Vorher riefen diese Tests zwei eigens dafuer oeffentlich gemachte
/// Methoden auf - die sind jetzt wieder privat.
///
/// WaitForState, nicht WaitForAssertion: Die Klappliste entsteht ueber mehrere
/// Renderdurchgaenge, und WaitForAssertion meldet in NUnit die gescheiterten
/// Zwischenversuche als "Multiple failures or warnings in test" - der Test faellt dann
/// durch, obwohl die Zusicherung am Ende zutrifft (beim Planschreiben real erlebt).
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class AuswahlfeldTests : SeitenTestBasis
{
    private static readonly List<Auswahleintrag> Drei =
    [
        new(1, "Flöte"), new(2, "Trommel"), new(3, "Fanfare"),
    ];

    /// Der Sprungknopf, an dem gesucht wird, was ihn ausmacht - nicht am Elementnamen.
    /// `FindAll("a")` war blind: `MudIconButton` rendert nur MIT `Href` ein <a>, sonst ein
    /// <button>. Geht die Bedingung auf `ZielFuer` verloren, steht neben jedem der
    /// Auswahlfelder ein toter Knopf, der Vorleseprogrammen eine Sprungmoeglichkeit ansagt,
    /// die es nicht gibt - und genau das blieb gruen (Befund B1 der Modulpruefung).
    private const string Sprungknopf = "[aria-label$='in neuem Tab öffnen']";

    private int? gemeldet;
    private bool gemeldetWurde;

    private IRenderedComponent<Auswahlfeld> Gerendert(int? wert = null) =>
        Render<Auswahlfeld>(p => p
            .Add(f => f.Label, "Instrumententyp")
            .Add(f => f.Name, "instrumententyp")
            .Add(f => f.Eintraege, Drei)
            .Add(f => f.Wert, wert)
            .Add(f => f.WertChanged, (int? w) => { gemeldet = w; gemeldetWurde = true; }));

    [Test]
    public void Zeigt_den_Text_zum_gesetzten_Wert()
    {
        var feld = Gerendert(2);
        Assert.That(feld.Find("input[name=instrumententyp]").GetAttribute("value"), Is.EqualTo("Trommel"));
    }

    [Test]
    public void Ohne_Wert_bleibt_das_Feld_leer()
    {
        var feld = Gerendert();
        Assert.That(feld.Find("input[name=instrumententyp]").GetAttribute("value"), Is.Empty);
    }

    [Test]
    public void Sucht_ohne_Ruecksicht_auf_Gross_und_Kleinschreibung()
    {
        var klappliste = Render<MudPopoverProvider>();
        var feld = Gerendert();

        feld.Find("input[name=instrumententyp]").Input("fanf");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(klappliste.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim()),
            Is.EqualTo(new[] { "Fanfare" }));
    }

    /// Dasselbe mit einer LANGEN Liste - und erst das deckt den Fehler ab.
    ///
    /// Der Test darunter prueft seit jeher "bietet alles an", aber mit drei Eintraegen: Er
    /// stiess nie an MudAutocompletes Standardgrenze von zehn und blieb deshalb gruen,
    /// waehrend das Feld im Betrieb genau zehn von 59 aktiven Mitgliedern zeigte (Befund des
    /// Nutzers vom 2026-09-18). Eine Zusicherung, die nur unterhalb der Grenze prueft, sagt
    /// ueber die Grenze nichts.
    [Test]
    public void Auch_eine_lange_Liste_wird_vollstaendig_angeboten()
    {
        List<Auswahleintrag> viele = [.. Enumerable.Range(1, 25).Select(i => new Auswahleintrag(i, $"Mitglied {i:00}"))];

        var klappliste = Render<MudPopoverProvider>();
        var feld = Render<Auswahlfeld>(p => p
            .Add(f => f.Label, "Mitglied")
            .Add(f => f.Name, "mitglied")
            .Add(f => f.Eintraege, viele)
            .Add(f => f.WertChanged, (int? w) => { }));

        // Leerraum statt leerem Text - wie im Test darunter: Ein leerer String loest kein
        // Eingabeereignis aus, die Klappliste oeffnet dann gar nicht.
        feld.Find("input[name=mitglied]").Input("  ");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(klappliste.FindAll("div.mud-list-item"), Has.Count.EqualTo(25),
            "MudAutocomplete schneidet ohne MaxItems=null bei zehn ab");
    }

    /// Ohne Suchtext muss das Feld alles anbieten, sonst waere es fuer kurze Listen
    /// unbrauchbar - Leerraum allein ist kein Suchtext.
    [Test]
    public void Ohne_Suchtext_bietet_das_Feld_alles_an()
    {
        var klappliste = Render<MudPopoverProvider>();
        var feld = Gerendert();

        feld.Find("input[name=instrumententyp]").Input("  ");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(klappliste.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim()),
            Is.EqualTo(new[] { "Fanfare", "Flöte", "Trommel" }));
    }

    /// Befund B6 der Handpruefung: Bei MudAutocomplete ist der angezeigte Text zugleich der
    /// Suchtext. Ein gesetztes Feld oeffnete darum eine Klappliste mit genau einem Eintrag -
    /// seinem eigenen. Gemessen am Kundenstatus: Feld auf "Erstanfrage", Klappliste
    /// `["Erstanfrage"]`; erst nach Leeren des Textes `["Erstanfrage","Kunde"]`. Bei zwei
    /// Werten heisst das: Zum Wechseln muss man das Feld erst leeren.
    ///
    /// Gewaehltes Verhalten: Steht im Feld unveraendert der Text des gewaehlten Eintrags, hat
    /// der Benutzer noch nichts gesucht - dann verhaelt sich das Feld wie eine gewoehnliche
    /// Klappliste und bietet alles an. Geoeffnet wird hier ueber den Aufklappknopf des Feldes,
    /// also mit derselben Geste wie im Browser.
    [Test]
    public void Ein_gesetztes_Feld_bietet_beim_Oeffnen_alle_Eintraege_an()
    {
        var klappliste = Render<MudPopoverProvider>();
        var feld = Gerendert(2);

        feld.Find("button.mud-input-adornment-icon-button").Click();

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(klappliste.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim()),
            Is.EqualTo(new[] { "Fanfare", "Flöte", "Trommel" }),
            "Nur der eigene Wert waere keine Auswahl.");
    }

    /// Die Gegenprobe, ohne die der Test darueber auch gegen ein "filtert gar nicht mehr"
    /// gruen bliebe: Ab dem ersten selbst getippten Zeichen wird wieder gefiltert - auch dann,
    /// wenn das Feld schon einen Wert traegt.
    [Test]
    public void Ein_gesetztes_Feld_filtert_weiterhin_sobald_getippt_wird()
    {
        var klappliste = Render<MudPopoverProvider>();
        var feld = Gerendert(2);

        feld.Find("input[name=instrumententyp]").Input("fl");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(klappliste.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim()),
            Is.EqualTo(new[] { "Flöte" }));
    }

    [Test]
    public void Eine_Auswahl_meldet_die_Id_zurueck()
    {
        var klappliste = Render<MudPopoverProvider>();
        var feld = Gerendert();

        feld.Find("input[name=instrumententyp]").Input("fanf");
        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        klappliste.FindAll("div.mud-list-item").First().Click();

        klappliste.WaitForState(() => gemeldetWurde);
        Assert.That(gemeldet, Is.EqualTo(3));
    }

    /// Leeren muss ein ausdrueckliches null melden, nicht "nichts passiert" - sonst bliebe
    /// ein einmal gesetzter Fremdschluessel unloeschbar. Den Weg dorthin nimmt
    /// ResetValueOnEmptyText in Auswahlfeld.razor.
    [Test]
    public void Leeren_meldet_null_zurueck()
    {
        var feld = Gerendert(2);

        feld.Find("input[name=instrumententyp]").Input("");

        feld.WaitForState(() => gemeldetWurde);
        Assert.That(gemeldet, Is.Null);
    }

    /// Der Sprungknopf fuehrt zur Detailseite des gewaehlten Datensatzes - als echter
    /// Verweis, damit er per Tabulator erreichbar ist (Lehre 4 aus Plan 3), und in einem
    /// neuen Tab, damit das begonnene Formular nicht verloren geht.
    [Test]
    public void Mit_ZielFuer_steht_neben_dem_Feld_ein_Sprungknopf()
    {
        var feld = Render<Auswahlfeld>(p => p
            .Add(f => f.Label, "Mitglied")
            .Add(f => f.Name, "mitglied")
            .Add(f => f.Eintraege, Drei)
            .Add(f => f.Wert, (int?)2)
            .Add(f => f.ZielFuer, (Func<int, string>)(id => $"/mitglieder/{id}/bearbeiten")));

        var knopf = feld.Find("a[aria-label='Trommel in neuem Tab öffnen']");
        Assert.That(knopf.GetAttribute("href"), Is.EqualTo("/mitglieder/2/bearbeiten"));
        Assert.That(knopf.GetAttribute("target"), Is.EqualTo("_blank"));
    }

    /// Ohne gewaehlten Wert gaebe es kein Ziel - dann steht der Knopf gar nicht erst da,
    /// statt ins Leere zu fuehren.
    [Test]
    public void Ohne_gewaehlten_Wert_gibt_es_keinen_Sprungknopf()
    {
        var feld = Render<Auswahlfeld>(p => p
            .Add(f => f.Label, "Mitglied")
            .Add(f => f.Name, "mitglied")
            .Add(f => f.Eintraege, Drei)
            .Add(f => f.Wert, (int?)null)
            .Add(f => f.ZielFuer, (Func<int, string>)(id => $"/mitglieder/{id}/bearbeiten")));

        Assert.That(feld.FindAll(Sprungknopf), Is.Empty);
    }

    [Test]
    public void Ohne_ZielFuer_bleibt_das_Feld_wie_bisher()
    {
        var feld = Gerendert(2);

        Assert.That(feld.FindAll(Sprungknopf), Is.Empty);
    }

    /// Der Umschlag muss selbst wachsen. MudBlazor gibt `.mud-select` ein `flex-grow: 1` -
    /// vor diesem Umschlag war das Feld das Flex-Element und wuchs von allein. Der Umschlag
    /// bemisst sich dagegen nach seinem Inhalt, und `flex-grow-1` am Feld half nicht: Die
    /// Klasse landet dort auf dem inneren `div.mud-input-control`, dessen Elternelement
    /// `display: block` ist. In den drei Flexzeilen mit einem Auswahlfeld (Dateiliste,
    /// Erziehungsberechtigte, Instrumentenzuordnungen) schrumpfte das Feld dadurch auf seine
    /// Eigenbreite - Befund B2 der Modulpruefung. Die Sichtpruefung im Browser macht
    /// Aufgabe 9; hier steht nur fest, an welchem Element die Klasse haengt.
    [Test]
    public void Der_Umschlag_traegt_das_Wachstum_nicht_das_Feld_darin()
    {
        var feld = Gerendert(2);

        var umschlag = feld.Find("div.d-flex");
        Assert.Multiple(() =>
        {
            Assert.That(umschlag.ClassList, Does.Contain("flex-grow-1"),
                "Der Umschlag ist das Flex-Element - ohne flex-grow waechst er nicht mit.");
            Assert.That(feld.Find("div.mud-input-control").ClassList, Does.Not.Contain("flex-grow-1"),
                "Am Feld ist die Klasse wirkungslos; dort stehengelassen liest die naechste "
                + "Aenderung sie als die tragende Stelle.");
        });
    }

    // --- Die Reihenfolge der Einträge (Nutzer am 2026-09-19) ---
    //
    // "Alle Lookups sollten nach einem Sortierfeld (wenn vorhanden) sortiert sein, oder -
    // wenn nicht vorhanden, nach Alphabet."

    private IRenderedComponent<Auswahlfeld> MitEintraegen(params Auswahleintrag[] eintraege) =>
        Render<Auswahlfeld>(p => p
            .Add(f => f.Label, "Probe")
            .Add(f => f.Name, "probe")
            .Add(f => f.Eintraege, (IReadOnlyList<Auswahleintrag>)eintraege)
            .Add(f => f.WertChanged, (int? w) => { }));

    private static List<string> Angeboten(IRenderedComponent<MudPopoverProvider> klappliste) =>
        [.. klappliste.FindAll("div.mud-list-item").Select(e => e.TextContent.Trim())];

    [Test]
    public void Ohne_Sortierfeld_wird_alphabetisch_sortiert()
    {
        var klappliste = Render<MudPopoverProvider>();
        var feld = MitEintraegen(new(1, "Trommel"), new(2, "Flöte"), new(3, "Fanfare"));

        feld.Find("input[name=probe]").Input("  ");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(Angeboten(klappliste), Is.EqualTo(new[] { "Fanfare", "Flöte", "Trommel" }));
    }

    /// Das Sortierfeld schlägt das Alphabet - so hält der Verein seine Register in der
    /// Reihenfolge, in der sie im Zug stehen, nicht in der des Wörterbuchs.
    [Test]
    public void Mit_Sortierfeld_gilt_dessen_Reihenfolge()
    {
        var klappliste = Render<MudPopoverProvider>();
        var feld = MitEintraegen(new(1, "Trommel", 10), new(2, "Flöte", 20), new(3, "Fanfare", 30));

        feld.Find("input[name=probe]").Input("  ");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(Angeboten(klappliste), Is.EqualTo(new[] { "Trommel", "Flöte", "Fanfare" }));
    }

    /// Einträge ohne Sortierfeld stehen hinter denen mit - so bleibt ein bewusst
    /// vorangestellter Eintrag ("Alle" mit -1) oben.
    [Test]
    public void Eintraege_ohne_Sortierfeld_stehen_hinten()
    {
        var klappliste = Render<MudPopoverProvider>();
        var feld = MitEintraegen(new(1, "Zeder"), new(2, "Alle", -1), new(3, "Ahorn"));

        feld.Find("input[name=probe]").Input("  ");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(Angeboten(klappliste), Is.EqualTo(new[] { "Alle", "Ahorn", "Zeder" }));
    }

    /// Umlaute gehören zu ihrem Grundbuchstaben, nicht hinter Z - `StringComparer.Ordinal`
    /// stellte "Ähre" hinter "Zeder".
    [Test]
    public void Umlaute_stehen_bei_ihrem_Grundbuchstaben()
    {
        var klappliste = Render<MudPopoverProvider>();
        var feld = MitEintraegen(new(1, "Zeder"), new(2, "Ähre"), new(3, "Birke"));

        feld.Find("input[name=probe]").Input("  ");

        klappliste.WaitForState(() => klappliste.FindAll("div.mud-list-item").Count > 0);
        Assert.That(Angeboten(klappliste), Is.EqualTo(new[] { "Ähre", "Birke", "Zeder" }));
    }
}
