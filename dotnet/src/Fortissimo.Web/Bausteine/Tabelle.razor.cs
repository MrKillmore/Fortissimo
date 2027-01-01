using System.Globalization;
using Microsoft.AspNetCore.Components;

using MudBlazor;

namespace Fortissimo.Web.Bausteine;

/// Eine Spalte der Tabelle. `Text` liefert, was angezeigt **und** durchsucht **und**
/// (mangels `Sortwert`) sortiert wird - eine einzige Quelle, damit Suche und Anzeige nie
/// auseinanderlaufen.
///
/// `Sortwert` ist die Ausnahme fuer Spalten, deren Anzeige eine andere Reihenfolge ergibt
/// als ihr Inhalt: "01.12.2026" steht als Zeichenkette vor "31.01.2026", als Datum
/// dahinter. `null` ist erlaubt und sortiert vorn. Gesucht wird weiterhin ueber `Text` -
/// wer nach "12.2026" sucht, sucht das, was er sieht.
///
/// `ImmerSuchen` ist die ausdrueckliche Ausnahme zur Regel "eine ausgeblendete Spalte darf
/// nicht filtern" (siehe `Passt`). Sparsam setzen: Jede so gekennzeichnete Spalte laesst
/// Zeilen aus einem Grund verschwinden, den der Benutzer auf dem Schirm nicht sieht.
public sealed record Spalte<T>(string Titel, Func<T, string> Text, bool StandardVerborgen = false, Func<T, IComparable?>? Sortwert = null, bool ImmerSuchen = false)
{
    /// Ein eigener Zellinhalt - ein Kontrollkaestchen, eine Klappliste, eine Statusmarke.
    /// `Text` bleibt trotzdem Pflicht und speist Suche, Sortierung und Ausdruck: Wer nach
    /// "Zugesagt" sucht, sucht das Wort, nicht das Markup der Klappliste.
    public RenderFragment<T>? Inhalt { get; init; }
}

public partial class Tabelle<T>
{
    [Parameter, EditorRequired] public string SpeicherId { get; set; } = null!;
    [Parameter, EditorRequired] public IReadOnlyList<T> Items { get; set; } = [];
    [Parameter, EditorRequired] public IReadOnlyList<Spalte<T>> Spalten { get; set; } = [];
    [Parameter] public EventCallback<T> ZeileGewaehlt { get; set; }

    /// Mehrfachauswahl, optional: Bleibt `Auswahl` null, rendert die Tabelle keine
    /// Kontrollkaestchen.
    [Parameter] public HashSet<T>? Auswahl { get; set; }

    [Parameter] public EventCallback<HashSet<T>> AuswahlChanged { get; set; }

    /// Laesst das eigene Suchfeld weg und filtert nicht - fuer Seiten, deren Endpunkt besser
    /// sucht als der Browser (die Protokollseite muss auch die verborgene Spalte "Details"
    /// treffen). `suche` bleibt dann leer, `Passt` liefert fuer jede Zeile true.
    [Parameter] public bool OhneSuchfeld { get; set; }

    /// Der Titel des Ausdrucks - und zugleich der Schalter: Ohne ihn rendert die Tabelle
    /// keinen Druckknopf und braucht dafuer weder Api noch Dateien.
    [Parameter] public string? DruckTitel { get; set; }

    /// Optional: Gehört diese Liste zu EINEM Datensatz - die Zusagen eines Termins, die
    /// Anwesenheit einer Probe -, kann das erzeugte PDF dort abgelegt werden. Bei den
    /// Hauptlisten (Mitglieder, Termine, Kunden) bleibt es leer: Dort gibt es keinen
    /// einen Datensatz, an den die Liste gehörte.
    [Parameter] public Druckziel? DruckZiel { get; set; }

    /// Bedienelemente am ZEILENENDE, die keine Daten tragen - etwa ein Loeschknopf. Bewusst
    /// KEINE `Spalte<T>`: Eine Spalte stuende in der Spaltenauswahl (der Benutzer koennte
    /// den Loeschknopf dauerhaft ausblenden), im Ausdruck (eine leere Spalte mit der
    /// Ueberschrift "Löschen") und waere ein Sortierziel.
    ///
    /// Abgrenzung zu `Spalte<T>.Inhalt`: Traegt die Zelle einen Wert der Zeile, den man
    /// suchen, sortieren und drucken will, ist es eine Spalte mit `Inhalt`. Traegt sie nur
    /// eine Handlung, gehoert sie hierher.
    [Parameter] public RenderFragment<T>? Zeilenaktionen { get; set; }

    /// Ist `Kennung` gesetzt, merkt sich die Tabelle nach jedem Rendern die Reihenfolge ihrer
    /// gefilterten und sortierten Zeilen. `Bausteine/Blaettern` liest sie unter derselben
    /// `SpeicherId` und blaettert damit in genau der Liste, aus der der Benutzer kam.
    [Parameter] public Func<T, int>? Kennung { get; set; }

    /// Eine CSS-Klasse je Zeile - fuer Zustaende, die man beim Ueberfliegen sehen soll, ohne
    /// zu lesen (Zugesagte gruen, Abgesagte gedaempft).
    ///
    /// **Der Zustand haengt trotzdem nie ALLEIN an der Farbe**: Die Statusspalte daneben
    /// nennt ihn im Klartext, und der Ausdruck traegt ohnehin nur Text. `null` oder eine
    /// leere Zeichenkette heisst "keine Zusatzklasse".
    [Parameter] public Func<T, string?>? ZeilenKlasse { get; set; }

    /// Zeigt ALLE Zeilen auf einem Schirm, ohne Blaetterung. Sparsam setzen: Die Vorgabe
    /// (25 je Seite) gibt es, damit eine Liste mit tausenden Zeilen nicht das gesamte DOM
    /// traegt. Gesetzt an der Anwesenheitsliste eines Termins - wer mit dem Tablet neben dem
    /// Zug steht und hundert Haken setzt, braucht alle Namen untereinander.
    [Parameter] public bool OhneBlaettern { get; set; }

    /// Was im Rumpf steht, wenn `Items` SELBST leer ist - also ein Filter VOR der Tabelle
    /// nichts uebrig laesst. Ohne diesen Text schweigt die Tabelle: `KeineTreffer` verlangt
    /// `Items.Count > 0`, und der `LeerText` der Seite haengt an der UNGEFILTERTEN Liste -
    /// der Benutzer saehe eine Kopfzeile, darunter nichts und "0-0 von 0".
    [Parameter] public string? KeinInhaltText { get; set; }

    /// Die Handlungen dieser Liste, in der Werkzeugleiste neben Drucken und Spaltenauswahl.
    /// Gedacht vor allem fuer das Anlegen ("Neues Musikstück"); was die ganze Seite betrifft
    /// und nicht die Liste, gehoert weiterhin in `Seitenkopf.Aktionen`.
    [Parameter] public RenderFragment? Werkzeuge { get; set; }

    /// <summary>
    /// Die linke Seite derselben Werkzeugleiste, unmittelbar hinter dem Suchfeld: das,
    /// wonach man die Liste EINGRENZT, im Unterschied zu dem, was man mit ihr TUT.
    ///
    /// Bis v3.1.16 standen diese Eingrenzungen auf einer eigenen `Flaeche` mit
    /// `Feldgruppe` ueber der Liste - ein ganzer Kasten mit Rahmen und Ueberschrift fuer
    /// zwei Schalter. Der Nutzer hat das am 2026-09-16 als Platzverschwendung verworfen;
    /// seither gehoeren Vorauswahl, Kategorie- und Jahresfilter in diese Zeile.
    ///
    /// Bringt die Seite ihr eigenes Suchfeld mit (das Protokoll sucht auf dem Server),
    /// steht es hier als erstes Element und `OhneSuchfeld` schaltet das eingebaute ab -
    /// zwei Suchfelder nebeneinander waeren die schlechtere Antwort.
    /// </summary>
    [Parameter] public RenderFragment? WerkzeugeLinks { get; set; }

    [Inject] private ISpaltenspeicher Speicher { get; set; } = null!;

    [Inject] private IReihenfolgespeicher Reihenfolge { get; set; } = null!;

    [Inject] private IListenstandspeicher Listenstand { get; set; } = null!;

    /// Die Vorauswahl der Seite - was ueber der Liste steht (bei den Mitgliedern etwa
    /// "Aktive"). Die Tabelle DEUTET den Wert nicht, sie merkt ihn nur: Was er bedeutet,
    /// weiss allein die Seite.
    [Parameter] public string? Vorauswahl { get; set; }

    /// Meldet der Seite die gemerkte Vorauswahl zurueck, wenn die Liste wieder aufgeht.
    /// Ohne diesen Rueckweg stuende die Tabelle auf Seite 3 einer Auswahl, die die Seite
    /// laengst zurueckgesetzt hat.
    [Parameter] public EventCallback<string?> VorauswahlWiederhergestellt { get; set; }

    /// Die zuletzt gemerkte Reihenfolge, um nicht bei jedem Rendern zu schreiben.
    private string gemerkt = "";

    /// Ob der gemerkte Stand gelesen ist. Bis dahin bleibt das MudTable ungebaut - sonst
    /// entstuende es mit leerem Stand, und sein erster Aufbau ist der einzige, bei dem
    /// `InitialDirection` gilt. Der Wert kommt aus dem sessionStorage, das dauert keine
    /// Millisekunde; ein sichtbares Flackern gibt es nicht.
    private bool standGeladen;

    /// Der zuletzt geschriebene Listenstand - dieselbe Sparsamkeit wie bei `gemerkt`.
    private Listenstand letzterStand = Bausteine.Listenstand.Leer;

    /// Erst nach dem Wiederherstellen darf geschrieben werden. Ohne diese Sperre
    /// ueberschriebe der erste Renderdurchgang - Seite 0, keine Sortierung - genau den
    /// Stand, der gerade geladen werden soll.
    private bool wiederhergestellt;


    private SpaltenStand stand = SpaltenStand.Leer();
    private string suche = "";

    /// Die waehlbaren Zeilenzahlen - eine Quelle fuer den Blaetterbalken UND fuer die
    /// Pruefung beim Wiederherstellen.
    private static readonly int[] ZeilenOptionen = [25, 50, 100];

    /// Zeilen je Seite. Ein Feld und kein fester Wert, weil MudTable den Parameter bei
    /// jedem Rendern der aeusseren Komponente neu zugewiesen bekaeme - die Wahl des
    /// Benutzers waere nach dem naechsten Sortierklick wieder weg.
    private int zeilenJeSeite = ZeilenOptionen[0];

    private void ZeilenJeSeiteGeaendert(int wert)
    {
        zeilenJeSeite = wert;
        StateHasChanged();
    }

    /// Referenz auf das MudTable, um an dessen gefilterte Zeilen zu kommen - gedruckt wird,
    /// was die Tabelle zeigt.
    private MudBlazor.MudTable<T>? tabelle;

    private IEnumerable<Spalte<T>> Sichtbare => Spalten.Where(s => !stand.Verborgen.Contains(s.Titel));

    protected override async Task OnInitializedAsync()
    {
        var gemerkterStand = await Listenstand.Lade(SpeicherId);
        suche = gemerkterStand.Suche;
        // Nur ein Wert, den der Blaetterbalken auch anbietet. Im Sitzungsspeicher kann ein
        // Rest aus einer frueheren Fassung stehen, und `int.MaxValue` steht dort bei jeder
        // Liste ohne Blaetterung - beides darf die Liste nicht umreissen.
        if (ZeilenOptionen.Contains(gemerkterStand.ProSeite)) zeilenJeSeite = gemerkterStand.ProSeite;
        letzterStand = gemerkterStand;
        if (gemerkterStand.Vorauswahl is not null && VorauswahlWiederhergestellt.HasDelegate)
            await VorauswahlWiederhergestellt.InvokeAsync(gemerkterStand.Vorauswahl);

        stand = await Speicher.Lade(SpeicherId);
        // Beim ersten Besuch gelten die Vorgaben der Seite; danach entscheidet der Benutzer.
        // `Angepasst` statt einer Leerpruefung auf Verborgen: Wer eine vorgabeweise
        // verborgene Spalte wieder einblendet, speichert `Verborgen = []` zurueck - das
        // waere von "nie gespeichert" nicht zu unterscheiden, und die Vorgaben griffen beim
        // naechsten Laden erneut.
        if (!stand.Angepasst)
        {
            foreach (var s in Spalten.Where(s => s.StandardVerborgen)) stand.Verborgen.Add(s.Titel);
            stand = stand with { Angepasst = true };
            await Speicher.Speichere(SpeicherId, stand);
        }

        // ZULETZT: Ab hier darf gebaut werden, alles Gemerkte ist da.
        standGeladen = true;
    }

    /// Nach dem Rendern, nicht davor: `FilteredItems` steht erst, wenn MudTable gefiltert und
    /// sortiert hat. Geschrieben wird nur bei echter Aenderung - sonst liefe bei jedem
    /// Rendern ein JS-Aufruf.
    ///
    /// Die Suche loest dieses Rendern von selbst aus (`suche` ist ein Feld dieser
    /// Komponente), die Sortierung nicht: Sie liegt im MudTable, dafuer steht der Rueckruf
    /// `SortDirectionChanged` am Sortierknopf in Tabelle.razor.
    protected override async Task OnAfterRenderAsync(bool ersteAnzeige)
    {
        await StellWieder();
        await MerkeStand();

        if (Kennung is null) return;
        var kennungen = (tabelle?.FilteredItems ?? Items).Select(Kennung).ToList();
        var text = string.Join(',', kennungen);
        if (text == gemerkt) return;
        gemerkt = text;
        await Reihenfolge.Speichere(SpeicherId, kennungen);
    }

    /// Setzt Seite und Sortierung auf den gemerkten Stand - **nach** dem ersten Rendern,
    /// weil `tabelle` vorher null ist und MudTable seine Zeilen noch nicht kennt.
    ///
    /// Die Sortierung geht ueber `SetSortLabel` mit dem passenden Beschriftungselement;
    /// eine Spalte, die es nicht mehr gibt (umbenannt, ausgeblendet), wird stillschweigend
    /// uebergangen - ein Absturz waere die schlechtere Antwort auf einen alten Eintrag.
    /// Die Anfangsrichtung einer Spalte: fuer die gemerkte Sortierspalte die gemerkte
    /// Richtung, fuer alle anderen keine. MudTable wertet das beim ERSTEN Aufbau aus - genau
    /// dann, wenn die Liste wieder aufgeht.
    ///
    /// Eine Spalte, die es nicht mehr gibt (umbenannt oder ausgeblendet), faellt still durch:
    /// Dann steht die Liste unsortiert da, was allemal besser ist als ein Absturz wegen
    /// eines alten Eintrags im Sitzungsspeicher.
    private SortDirection Anfangsrichtung(Spalte<T> spalte) =>
        letzterStand.Sortierspalte == spalte.Titel
            ? letzterStand.Absteigend ? SortDirection.Descending : SortDirection.Ascending
            : SortDirection.None;

    private Task StellWieder()
    {
        // NICHT an `firstRender` haengen: Das erste Rendern der Komponente geschieht am
        // `await` in OnInitializedAsync, also OHNE Stand - und das MudTable gibt es dann
        // noch gar nicht. Gewartet wird auf beides, den Stand und die Tabelle.
        if (wiederhergestellt || !standGeladen || tabelle is null) return Task.CompletedTask;
        wiederhergestellt = true;

        // Die Sortierung stellt `Anfangsrichtung` im Markup her. Hier bleibt die Seite - und
        // die ZULETZT, weil ein Sortierwechsel MudTable auf die erste Seite zuruecksetzt.
        //
        // `NavigateTo` statt `CurrentPage = …`: Das Zuweisen eines fremden
        // Komponentenparameters verbietet BL0005, und die Methode ist ohnehin der Weg, den
        // auch der Blaetterbalken geht.
        if (letzterStand.Seite > 0) tabelle.NavigateTo(letzterStand.Seite);
        StateHasChanged();
        return Task.CompletedTask;
    }

    /// Schreibt den Stand, sobald er sich geaendert hat. Aus genau einer Quelle und nach dem
    /// Rendern - dieselbe Regel wie bei der Reihenfolge darueber.
    private async Task MerkeStand()
    {
        if (!wiederhergestellt || tabelle is null) return;

        var jetzt = new Listenstand(
            Suche: suche,
            Seite: tabelle.CurrentPage,
            ProSeite: tabelle.RowsPerPage,
            Sortierspalte: tabelle.Context?.CurrentSortLabel?.SortLabel,
            Absteigend: tabelle.Context?.SortDirection == SortDirection.Descending,
            Vorauswahl: Vorauswahl);

        if (jetzt == letzterStand) return;
        letzterStand = jetzt;
        await Listenstand.Speichere(SpeicherId, jetzt);
    }

    /// Durchsucht werden die sichtbaren Spalten PLUS die mit `ImmerSuchen`. Die Regel bleibt
    /// "eine ausgeblendete Spalte darf nicht filtern" - sonst verschwinden Zeilen aus einem
    /// Grund, den niemand sehen kann.
    private IEnumerable<Spalte<T>> Durchsuchte =>
        Spalten.Where(s => !stand.Verborgen.Contains(s.Titel) || s.ImmerSuchen);

    private bool Passt(T zeile) =>
        suche.Length == 0 ||
        Durchsuchte.Any(s => s.Text(zeile).Contains(suche, StringComparison.CurrentCultureIgnoreCase));

    /// Es GIBT Zeilen, aber die Suche laesst keine uebrig. Bewusst aus `Items` und `Passt`
    /// gerechnet und NICHT aus `tabelle.FilteredItems`: Die Zusicherung soll an der eigenen
    /// Filterregel haengen, nicht an MudTables Renderstand, der beim ersten Durchlauf noch
    /// gar nicht steht.
    ///
    /// Eine leere `Items`-Liste ist ausdruecklich KEIN Treffer-Fall: Dort steht der
    /// `LeerText` der Seite ueber `Bausteine/Ladezustand`, und der ist fachlich genauer.
    private bool KeineTreffer => Items.Count > 0 && !Items.Any(Passt);

    /// Nur die sichtbaren Spalten, in ihrer Reihenfolge - eine ausgeblendete Spalte gehoert
    /// so wenig in den Ausdruck wie in die Suche.
    private List<string> DruckSpalten() => [.. Sichtbare.Select(s => s.Titel)];

    /// Nur die gefilterten Zeilen, aber **alle** davon: Geblaettert wird auf dem Schirm, der
    /// Ausdruck bekommt die ganze Liste.
    private List<List<string>> DruckZeilen()
    {
        var spalten = Sichtbare.ToList();
        return [.. (tabelle?.FilteredItems ?? Items).Select(z => spalten.Select(s => s.Text(z)).ToList())];
    }

    /// Deutsche Sortierung fuer Zeichenketten: `CultureInfo.CurrentCulture` stellt Moeller
    /// zwischen Ahrens und Zeiler. Ordinal wuerde ihn dahinter einsortieren, weil 'ö'
    /// oberhalb von 'z' liegt. Fuer alles andere entscheidet `CompareTo`; eine Spalte liefert
    /// immer denselben Typ, gemischte Vergleiche koennen also nicht entstehen.
    private static Comparison<T> Vergleich(Spalte<T> spalte)
    {
        Func<T, IComparable?> schluessel = spalte.Sortwert ?? (zeile => spalte.Text(zeile));
        return (a, b) =>
        {
            var links = schluessel(a);
            var rechts = schluessel(b);
            if (links is null) return rechts is null ? 0 : -1;
            if (rechts is null) return 1;
            if (links is string ls && rechts is string rs)
                return string.Compare(ls, rs, CultureInfo.CurrentCulture, CompareOptions.None);
            return links.CompareTo(rechts);
        };
    }

    private async Task Umschalten(Spalte<T> spalte)
    {
        if (!stand.Verborgen.Remove(spalte.Titel)) stand.Verborgen.Add(spalte.Titel);
        await Speicher.Speichere(SpeicherId, stand);
    }

    private Task ZeileKlick(MudBlazor.TableRowClickEventArgs<T> ereignis) =>
        ereignis.Item is null ? Task.CompletedTask : ZeileGewaehlt.InvokeAsync(ereignis.Item);

    /// Traegt die deutsche Sortierung in MudTables eigenen Mechanismus: `MudTableSortLabel`
    /// vergleicht ueber `IComparable`, dieser Schluessel liefert das ueber `Vergleich`.
    // Ausdruecklich kein primaerer Konstruktor: Dessen Parameter sind nur auf der eigenen
    // Instanz sichtbar, "andereInstanz.zeile" (fuer den Vergleich zweier Zeilen) waere damit
    // nicht erreichbar.
    private sealed class SortSchluessel : IComparable
    {
        private readonly T zeile;
        private readonly Spalte<T> spalte;

        public SortSchluessel(T zeile, Spalte<T> spalte)
        {
            this.zeile = zeile;
            this.spalte = spalte;
        }

        public int CompareTo(object? andere) => andere is SortSchluessel s ? Vergleich(spalte)(zeile, s.zeile) : 0;
    }
}
