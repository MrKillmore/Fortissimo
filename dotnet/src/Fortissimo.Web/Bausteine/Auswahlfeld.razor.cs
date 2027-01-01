using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Bausteine;

/// Ein Eintrag der Auswahl - Id, Anzeigetext und wo er in der Liste steht.
///
/// `Sortierung` traegt den Wert eines Sortierfelds, wo es eines gibt (Stammdatenwerte haben
/// eines). Ohne Angabe sortiert das Feld alphabetisch - Nutzer am 2026-09-19: "alle Lookups
/// sollten nach einem Sortierfeld (wenn vorhanden) sortiert sein, oder - wenn nicht
/// vorhanden, nach Alphabet".
public sealed record Auswahleintrag(int Id, string Text, int? Sortierung = null)
{
    /// Die Regel fuer abschaltbare Nachschlagewerte, einmal statt in jedem Stammdaten-Dialog
    /// neu erfunden: aktiv, plus der aktuell zugeordnete Wert. Ein abgeschalteter
    /// Fremdschluessel darf aus dem Feld nicht verschwinden - er bleibt in der Tabelle ohnehin
    /// mit Namen stehen -, aber neu zuordnen laesst sich nur ein aktiver Wert.
    public static IReadOnlyList<Auswahleintrag> Aus<T>(IEnumerable<T> werte, int? aktuelleId,
        Func<T, int> id, Func<T, bool> aktiv, Func<T, string> text, Func<T, int>? sortierung = null) =>
        [.. werte.Where(w => aktiv(w) || id(w) == aktuelleId)
            .Select(w => new Auswahleintrag(id(w), text(w), sortierung?.Invoke(w)))];

    /// Dieselbe Regel fuer eine Mehrfachauswahl (Kaestchenliste): An die Stelle der einen
    /// aktuellen Id tritt die Menge der bereits gewaehlten. Bleibt beim Ursprungstyp `T`
    /// statt nach Auswahleintrag umzufuellen, weil eine Kaestchenliste mehr braucht als Id
    /// und Text (siehe InstrumententypDialog).
    public static IEnumerable<T> Aus<T>(IEnumerable<T> werte, IReadOnlySet<int> gewaehlt,
        Func<T, int> id, Func<T, bool> aktiv) =>
        werte.Where(w => aktiv(w) || gewaehlt.Contains(id(w)));
}

public partial class Auswahlfeld
{
    [Parameter, EditorRequired] public string Label { get; set; } = null!;

    /// Der Wert des `name`-Attributs am Eingabefeld - ohne ihn findet ein Test das Feld nur
    /// ueber seine Beschriftung, und die aendert sich schneller als der Bezeichner.
    [Parameter, EditorRequired] public string Name { get; set; } = null!;

    [Parameter, EditorRequired] public IReadOnlyList<Auswahleintrag> Eintraege { get; set; } = [];

    [Parameter] public int? Wert { get; set; }

    [Parameter] public EventCallback<int?> WertChanged { get; set; }

    [Parameter] public bool Pflicht { get; set; }

    /// Zeigt das Feld rot mit "… ist erforderlich", ohne dass es beruehrt wurde. `Pflicht`
    /// allein meldet sich erst nach dem ersten Anfassen.
    [Parameter] public bool Fehlt { get; set; }

    /// Sperrt das Feld, solange die aufrufende Seite eine Folge der letzten Wahl noch
    /// laedt. Gebraucht vom Schnellfilter "Zugesagt fuer Termin" (`Empfaengerfilter`), der
    /// je Wahl einen eigenen Serveraufruf anstoesst - ein blosser Ladehinweis an der
    /// Beschriftung waere folgenlos.
    [Parameter] public bool Gesperrt { get; set; }

    /// Verweisziel zum gewaehlten Datensatz - ergibt neben dem Feld einen Sprungknopf, der
    /// ihn in einem neuen Tab oeffnet, damit das begonnene Formular nicht verloren geht.
    /// Nur fuer Nachschlagewerte mit eigener Detailseite (Mitglied, Kunde), nicht fuer reine
    /// Stammdaten.
    [Parameter] public Func<int, string>? ZielFuer { get; set; }

    /// <summary>
    /// Das Feld steht in einer Werkzeugleiste, nicht in einem Formular.
    ///
    /// Dann gilt dort, was fuer das Suchfeld schon immer galt: **Platzhalter statt
    /// schwebendem Label** (das treibt die Bauhoehe eines Outlined-Feldes hoch), kein
    /// `mb-3` (der Abstand zur naechsten Formularzeile - in einer Leiste gibt es keine),
    /// und mittig statt oben ausgerichtet. Gemessen am Dateibrowser: 60 px gegen 37 px der
    /// Knoepfe daneben, 12 px zu hoch sitzend (Nutzerbefund vom 2026-09-16).
    ///
    /// Der Name geht dabei nicht verloren - er wandert ins `aria-label`. Ein Platzhalter
    /// allein waere keiner: Er verschwindet beim Tippen, und manche Vorleseprogramme lesen
    /// ihn gar nicht.
    /// </summary>
    [Parameter] public bool InLeiste { get; set; }

    /// <summary>
    /// Wie breit das Feld hoechstens werden darf, als CSS-Laenge ("14rem"). Ohne Angabe
    /// bleibt es wie bisher unbegrenzt.
    /// </summary>
    /// <remarks>
    /// Der Deckel ist kein Schmuck, sondern Folge des Umschlags: Der traegt `flex-grow-1`
    /// (Begruendung im Markup), und in einer Flexzeile zieht das Feld sonst die ganze
    /// Breite an sich - ein Jahresfilter so breit wie der Bildschirm.
    ///
    /// Bis v3.1.33 wickelte deshalb **jede** Aufrufstelle ein `&lt;div style&gt;` darum:
    /// neun Stellen, fuenf verschiedene Werte, und der Kommentar am Baustein erklaerte
    /// zwar, WARUM der Deckel noetig ist, zog daraus aber keine Folge - also musste jede
    /// Stelle raten (Befund O-10). `MinBreite` dazu, wo ein Feld nicht beliebig schmal
    /// werden soll.
    /// </remarks>
    [Parameter] public string? Breite { get; set; }

    /// Wie breit das Feld mindestens bleibt ("12rem"). Siehe `Breite`.
    [Parameter] public string? MinBreite { get; set; }

    /// Der Stil des Umschlags aus `Breite`/`MinBreite` - leer, wenn keins von beidem
    /// gesetzt ist, damit ein `style=""` gar nicht erst im Markup landet.
    private string? Umschlagstil
    {
        get
        {
            var teile = new List<string>();
            if (MinBreite is not null) teile.Add($"min-width: {MinBreite}");
            if (Breite is not null) teile.Add($"max-width: {Breite}");
            return teile.Count == 0 ? null : string.Join("; ", teile) + ";";
        }
    }

    /// Nur fuer `PruefzustandZuruecksetzen` - siehe dort.
    private MudBlazor.MudAutocomplete<Auswahleintrag>? feld;

    private Auswahleintrag? Gewaehlt => Eintraege.FirstOrDefault(e => e.Id == Wert);

    /// Loescht die Fehlermeldung des Feldes, ohne seinen Wert anzuruehren
    /// (`ResetValidationAsync`, nicht `ResetAsync`). Gebraucht, wenn die aufrufende Seite den
    /// Wert nach einer erfolgreichen Handlung absichtlich leert: Bei `Pflicht="true"` stand
    /// danach sofort "… ist erforderlich" in Rot neben der gruenen Erfolgsmeldung. Ein
    /// absichtlich geleertes Feld ist nicht dasselbe wie ein vom
    /// Benutzer uebergangenes - erst wenn er es anfasst, wird wieder geprueft.
    public Task PruefzustandZuruecksetzen() => feld?.ResetValidationAsync() ?? Task.CompletedTask;

    private Task Waehle(Auswahleintrag? eintrag) => WertChanged.InvokeAsync(eintrag?.Id);

    /// Sucht ohne Ruecksicht auf Gross- und Kleinschreibung, wie die Tabelle. Leerer Text
    /// zeigt alles - so bleibt das Feld auch fuer kurze Listen eine gewoehnliche Klappliste.
    ///
    /// Der zweite Fall ist eine MudAutocomplete-Eigenheit: Der angezeigte Text IST der
    /// Suchtext. Ein gesetztes Feld oeffnete sonst eine Klappliste, in der nur der eigene
    /// Wert stand - zum Wechseln musste man das Feld erst leeren. Steht im Feld also
    /// unveraendert der Text des gewaehlten Eintrags, hat der Benutzer noch nichts gesucht,
    /// und das Feld verhaelt sich wie eine gewoehnliche Klappliste: alles anbieten. Ab dem
    /// ersten selbst getippten Zeichen wird wieder gefiltert.
    private IEnumerable<Auswahleintrag> Passende(string? text) =>
        string.IsNullOrWhiteSpace(text) || text == Gewaehlt?.Text
            ? Eintraege
            : Eintraege.Where(e => e.Text.Contains(text, StringComparison.CurrentCultureIgnoreCase));

    private Task<IEnumerable<Auswahleintrag>> Suche(string? text, CancellationToken ct) =>
        Task.FromResult(Sortiert(Passende(text)));

    /// Erst nach dem Sortierfeld, dann alphabetisch.
    ///
    /// **Hier und nicht bei den Aufrufern**: Manche bauen ihre Eintraege selbst
    /// (`new Auswahleintrag(...)` statt `Auswahleintrag.Aus`), und die waeren sonst
    /// unsortiert. Eintraege ohne Sortierfeld stehen hinter denen mit - so bleibt ein
    /// bewusst vorangestellter Eintrag ("Alle" mit Sortierung -1) oben.
    ///
    /// `StringComparer.CurrentCulture`, nicht `Ordinal`: Sonst stuende "Ähre" hinter "Zeder",
    /// weil Umlaute in der Zeichenreihenfolge nach Z kommen.
    private static IEnumerable<Auswahleintrag> Sortiert(IEnumerable<Auswahleintrag> eintraege) =>
        eintraege
            .OrderBy(e => e.Sortierung ?? int.MaxValue)
            .ThenBy(e => e.Text, StringComparer.CurrentCulture);
}
