using Fortissimo.Shared.Kunden;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Shared.Termine;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Die Klasse heisst `Termine` wie der Namensraum `Fortissimo.Shared.Termine`, den die
/// Ordner-`_Imports.razor` fuehrt - und wie `Fortissimo.Web.Seiten.Mein.Termine`. Beides
/// ist unproblematisch, solange der Name nirgends QUALIFIZIERT geschrieben wird (das waere
/// CS0118, dieselbe Falle wie bei `Api`).
public partial class Termine
{
    private enum Ansicht { Agenda, Tabelle, Pruefung }

    /// Die Reihenfolge der beiden Schalter. `Enum.GetValues` statt einer Handliste: Kaeme
    /// eine dritte Ansicht dazu, stuende sie sonst im Umschalter nicht.
    private static readonly IReadOnlyList<Ansicht> Ansichten = Enum.GetValues<Ansicht>();

    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private IListenstandspeicher Listenstand { get; set; } = null!;

    /// **Ein EIGENER Schluessel neben dem der Tabelle** ("termine").
    ///
    /// Auf allen uebrigen Listenseiten merkt die `Tabelle` die Vorauswahl mit. Hier geht
    /// das nicht: Jahr und Ansichtsumschalter stehen im Seitenkopf, und in der Agenda gibt
    /// es ueberhaupt keine Tabelle, die etwas merken koennte. Die Seite spricht den
    /// Speicher deshalb selbst an - unter einem anderen Schluessel, damit sie den
    /// Suchtext, die Seite und die Sortierung der Tabelle nicht ueberschreibt.
    private const string StandSchluessel = "termine-ansicht";

    /// Zwei Listen, weil `GET termine` zwei verschiedene Formen liefert: mit `?jahr=` einen
    /// `TerminMitZusagenDto` (Zusagestand fuer die Agenda), ohne ihn einen
    /// `TerminMitVorgaengenDto` (Stand von Spielauftrag und Rechnung fuer die Spalten).
    private List<TerminMitZusagenDto> jahrestermine = [];
    private List<TerminMitVorgaengenDto> alle = [];

    private List<TerminartDto> terminarten = [];
    private List<KundeDto> kunden = [];
    private List<int> jahre = [];
    private int jahr = DateTime.UtcNow.Year;
    private Ansicht ansicht = Ansicht.Agenda;

    /// Ob die Jahresliste fuer `jahr` schon geholt wurde. **Nicht `jahrestermine.Count == 0`
    /// abfragen**: Ein Jahr ohne Termine ist ein gueltiger Zustand, und die Agenda laedt
    /// sonst bei jedem Umschalten erneut. Gebraucht wird das Flag, seit die Seite in der
    /// TABELLENansicht aufgehen kann (gemerkter Stand) - dann ist die Jahresliste beim
    /// ersten Wechsel zur Agenda noch nie geholt worden.
    private bool jahrGeladen;
    private bool laeuft = true;
    private string? fehler;

    /// Als Methodengruppe, nicht als Lambda im Markup - dieselbe Falle wie bei
    /// Kunden.KennungVon (CS8917).
    private static int KennungVon(TerminMitVorgaengenDto t) => t.Id;

    /// Das Auswahlfeld arbeitet mit int-Ids; hier ist die Id die Jahreszahl selbst.
    ///
    /// Ist die Jahresliste leer - `termine/jahre` ist ausgefallen -, steht wenigstens das
    /// laufende Jahr zur Wahl: `Auswahlfeld.Gewaehlt` sucht den Eintrag zum gesetzten Wert,
    /// faende in einer leeren Liste keinen, und ueber einer Agenda, die sehr wohl ein Jahr
    /// zeigt, stuende ein leeres Pflichtfeld "Jahr".
    private IReadOnlyList<Auswahleintrag> Jahre
    {
        get
        {
            List<int> werte = jahre.Count > 0 ? jahre : [jahr];
            // Sortierwert -Jahr: Das Feld sortiert aufsteigend, gewollt ist das neueste
            // Jahr zuerst. Ohne Angabe sortierte es alphabetisch - also 2019 vor 2026.
            return [.. werte.Select(j => new Auswahleintrag(j, j.ToString(), -j))];
        }
    }

    /// Ein geleertes Jahresfeld darf die Agenda nicht auf "gar kein Jahr" stellen - dann
    /// stuende dort nichts und niemand wuesste, warum.
    private async Task JahrGewaehlt(int? gewaehlt)
    {
        if (gewaehlt is not { } j || j == jahr) return;
        jahr = j;
        await MerkeStand();
        await JahrLaden();
    }

    /// Schreibt Jahr und Ansicht in den Sitzungsspeicher - **zwei Werte in einem Feld**,
    /// getrennt durch einen senkrechten Strich ("2026|Tabelle"). Der `Listenstand` hat fuer
    /// die Vorauswahl genau ein Feld, und es DEUTET niemand ausser dieser Seite.
    private Task MerkeStand() =>
        Listenstand.Speichere(StandSchluessel, new Listenstand(Vorauswahl: $"{jahr}|{ansicht}"));

    /// Liest den gemerkten Stand zurueck. Liefert, was brauchbar war - alles Uebrige bleibt
    /// auf seiner Vorbelegung.
    ///
    /// Das Jahr wird hier NOCH NICHT gegen die Jahresliste geprueft: Die ist zu diesem
    /// Zeitpunkt noch nicht geholt. Das erledigt `OnInitializedAsync`, sobald sie dasteht.
    private static (int? Jahr, Ansicht? Ansicht) DeuteStand(string? gemerkt)
    {
        if (string.IsNullOrEmpty(gemerkt)) return (null, null);
        var teile = gemerkt.Split('|');
        var jahr = teile.Length > 0 && int.TryParse(teile[0], out var j) ? j : (int?)null;
        var ansicht = teile.Length > 1 && Enum.TryParse<Ansicht>(teile[1], out var a) ? a : (Ansicht?)null;
        return (jahr, ansicht);
    }

    /// Drei Namen statt dreier Ueberladungen, und das ist Absicht: `TerminartText` wird
    /// als METHODENGRUPPE in ein Razor-Attribut und in einen `Spalte<T>`-Konstruktor
    /// gereicht. Ueberladungen machen dort die Ableitung des Delegattyps schwer bis
    /// unmoeglich (dieselbe Familie wie CS8917 bei Lambdas im Markup) - mit eindeutigen
    /// Namen kann die Frage gar nicht erst entstehen.
    private string TerminartText(TerminMitVorgaengenDto t) => TerminartName(t.TerminartId);

    private string TerminartTextAgenda(TerminMitZusagenDto t) => TerminartName(t.TerminartId);

    /// "#8" statt einer stillen Luecke, wenn die Terminart nicht aufloest - eine Zahl in
    /// der Zelle zeigt wenigstens, dass dort etwas steht.
    private string TerminartName(int id) =>
        terminarten.FirstOrDefault(a => a.Id == id)?.Wert ?? $"#{id}";

    private string? KundeText(TerminMitVorgaengenDto t) => KundeName(t.KundeId) ?? t.KundeName;

    private string? KundeTextAgenda(TerminMitZusagenDto t) => KundeName(t.KundeId) ?? t.KundeName;

    private string? KundeName(int? id) =>
        id is not { } i ? null : kunden.FirstOrDefault(k => k.Id == i)?.Name ?? $"#{i}";

    private static string DatumText(DateTime? datum) => datum is null ? "–" : Anzeige.Tagesdatum(datum.Value);

    /// Alle DTO-Felder stehen als Spalten bereit; sichtbar sind nur wenige, alles Weitere
    /// ist ueber die Spaltenauswahl erreichbar.
    ///
    /// **Die Termin-Id hat seit v3.1.15 eine Spalte** (verborgen, einblendbar): Die
    /// Rechnungsnummer setzt sich aus ihr und einer laufenden Nummer zusammen - „1234001".
    /// Ohne diese Spalte verwiese das Dokument auf eine Zahl, die nirgends nachzuschlagen
    /// waere. AltId bleibt draussen: eine Altsystem-Nummer, die neuere Termine gar nicht
    /// haben.
    ///
    /// `ImmerSuchen` steht an genau EINER Spalte: Kunde. Gesucht wird ueber Bezeichnung,
    /// Terminart und Kunde, und Kunde ist die einzige davon, die verborgen ist. Sparsam,
    /// weil jede so gekennzeichnete Spalte Zeilen aus einem Grund verschwinden laesst, den
    /// der Benutzer auf dem Schirm nicht sieht.
    private List<Spalte<TerminMitVorgaengenDto>> Spalten =>
    [
        // Sortwert als Zahl: Nach der Anzeige sortiert stuende "10" vor "9".
        new("Nr.", t => t.Id.ToString(), StandardVerborgen: true, Sortwert: t => t.Id),
        new("Datum", t => Anzeige.Tagesdatum(t.Datum), Sortwert: t => t.Datum),
        new("Bezeichnung", t => t.Bezeichnung),
        new("Terminart", TerminartText),
        new("Status", t => Zusagedarstellung.Text(t.Status)),
        // Die Gage gehoert nicht in die Uebersicht, die auch beim Proben auf dem Tisch
        // liegt - wer sie braucht, blendet die Spalte ein.
        // "kostenlos" bei 0, Gedankenstrich bei NICHT ERFASST: Die Unterscheidung ist
        // fachlich - kein Preis heisst kein Abrechnungsreiter, Preis 0 heisst
        // Spielauftrag ohne Rechnung.
        new("Preis", t => t.PreisCent switch { null => "–", 0 => "kostenlos", int c => Anzeige.Euro(c) },
            StandardVerborgen: true, Sortwert: t => t.PreisCent ?? -1),
        new("Kunde", t => KundeText(t) ?? "–", StandardVerborgen: true, ImmerSuchen: true),
        new("Auftrittsort", t => t.Auftrittsort ?? "–", StandardVerborgen: true),
        new("Beginn", t => t.AuftrittsortUhrzeit ?? "–", StandardVerborgen: true),
        new("Treffpunkt", t => t.Treffpunkt ?? "–", StandardVerborgen: true),
        new("Treffpunktzeit", t => t.TreffpunktUhrzeit ?? "–", StandardVerborgen: true),
        new("Dauer gesamt", t => t.DauerGesamtMinuten is { } m ? $"{m} min" : "–",
            StandardVerborgen: true, Sortwert: t => t.DauerGesamtMinuten),
        new("Dauer Auftritt", t => t.DauerAuftrittMinuten is { } m ? $"{m} min" : "–",
            StandardVerborgen: true, Sortwert: t => t.DauerAuftrittMinuten),
        new("Öffentlich", t => t.OeffentlichSichtbar ? "Ja" : "Nein", StandardVerborgen: true),
        new("Ablaufplan", t => t.Ablaufplan ?? "–", StandardVerborgen: true),
        new("Zusage-Ablauf", t => DatumText(t.ZusageAblaufdatum), StandardVerborgen: true,
            Sortwert: t => t.ZusageAblaufdatum),
        new("Erinnerung gesendet", t => t.ErinnerungVorTerminGesendetAm is { } e ? Anzeige.Zeitpunkt(e) : "–",
            StandardVerborgen: true, Sortwert: t => t.ErinnerungVorTerminGesendetAm),
        new("Mindestbesetzung", t => t.Mindestbesetzung.Count == 0 ? "–" : $"{t.Mindestbesetzung.Count} Zeilen",
            StandardVerborgen: true, Sortwert: t => t.Mindestbesetzung.Count),
        // Der Stand der Abrechnung - sonst stuende er nur im geoeffneten Termin und
        // "welche Rechnung ist noch offen?" liesse sich nicht beantworten.
        new("Spielauftrag", t => Vorgangsdarstellung.TextOderStrich(t.Spielauftrag?.Status),
            StandardVerborgen: true),
        new("Rechnung", t => Vorgangsdarstellung.TextOderStrich(t.Rechnung?.Status),
            StandardVerborgen: true),
        new("Angelegt", t => Anzeige.Zeitpunkt(t.CreatedAt), StandardVerborgen: true,
            Sortwert: t => t.CreatedAt),
    ];

    protected override async Task OnInitializedAsync()
    {
        laeuft = true;

        // ZUERST der gemerkte Stand, noch vor dem Laden: Er entscheidet, WELCHES Jahr und
        // WELCHE Liste geholt werden. Nachtraeglich gesetzt, laedt die Seite zweimal - und
        // der Benutzer saehe kurz die falsche Ansicht.
        var (gemerktesJahr, gemerkteAnsicht) = DeuteStand((await Listenstand.Lade(StandSchluessel)).Vorauswahl);
        if (gemerkteAnsicht is { } a) ansicht = a;

        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            // NEBENLAEUFIG, nicht nacheinander: Keine der drei Abfragen haengt von einer
            // anderen ab. Terminarten und Kunden sind NEBENlisten - ihr Ausfall kostet
            // Namen, nicht die Liste (Ladehelfer.Notfalls). Die Jahresliste ist es ebenso:
            // ohne sie bleibt das laufende Jahr stehen, und die Agenda funktioniert.
            var terminartenAufgabe = Ladehelfer.Notfalls(Api.Terminarten());
            var kundenAufgabe = Ladehelfer.Notfalls(Api.Kunden());
            var jahreAufgabe = Ladehelfer.Notfalls(Api.TerminJahre());

            await Task.WhenAll(terminartenAufgabe, kundenAufgabe, jahreAufgabe);

            terminarten = await terminartenAufgabe;
            kunden = await kundenAufgabe;
            jahre = await jahreAufgabe;

            // Das gemerkte Jahr schlaegt die Vorbelegung - aber nur, wenn es die
            // Jahresliste ueberhaupt anbietet. Ein Jahr, das es nicht mehr gibt, zeigte
            // eine leere Agenda und ein Auswahlfeld mit einem Wert, den seine Klappliste
            // nicht kennt.
            if (gemerktesJahr is { } gj && (jahre.Count == 0 || jahre.Contains(gj))) jahr = gj;

            // Aufs laufende Jahr vorbelegen, wenn es Termine hat; sonst aufs juengste
            // vorhandene, damit die Ansicht nicht leer startet.
            // `TerminJahre` liefert das laufende Jahr immer mit - es fehlt also nur, wenn
            // die Abfrage selbst ausgefallen ist, und dann bleibt die Vorbelegung stehen.
            if (jahre.Count > 0 && !jahre.Contains(jahr)) jahr = jahre[0];

            // Nur die Liste holen, die auch gezeigt wird. Beim gewoehnlichen Aufbau ist das
            // die Agenda; steht die Tabellenansicht gemerkt, waere die Jahresliste ein
            // Umlauf fuer nichts - es sind ueber tausend Zeilen auf der anderen Seite.
            if (ansicht == Ansicht.Pruefung)
            {
                // Die Prueflisten-Komponente holt ihre Daten selbst.
            }
            else if (ansicht == Ansicht.Tabelle)
            {
                alle = await Api.Termine();
            }
            else
            {
                jahrestermine = await Api.TermineImJahr(jahr);
                jahrGeladen = true;
            }
        });
        laeuft = false;
    }

    /// Nur die Termine dieses Jahres nachladen - Terminarten, Kunden und Jahre bleiben
    /// stehen. Ein `OnInitializedAsync` von vorn holte drei Listen unnoetig erneut.
    private async Task JahrLaden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => jahrestermine = await Api.TermineImJahr(jahr));
        jahrGeladen = fehler is null;
        laeuft = false;
    }

    /// Die Tabelle laedt ALLE Termine, die Agenda eines - und beide erst, wenn man sie
    /// wirklich sehen will. Es sind ueber tausend Zeilen; sie beim Oeffnen der Seite
    /// mitzuholen, waere ein Umlauf, den die Standardansicht nie braucht.
    private async Task Umschalten(Ansicht gewaehlt)
    {
        if (ansicht == gewaehlt) return;
        ansicht = gewaehlt;
        // Der Fehler gehoert zur Ansicht, die ihn erzeugt hat. `Ladezustand` zeigt bei
        // gesetztem `Fehler` die Meldung STATT des Inhalts - ein fehlgeschlagener Abruf der
        // Gesamtliste machte sonst auch die Agenda unbrauchbar, obwohl ihre Termine im
        // Speicher stehen, und der Benutzer kam nur ueber ein Neuladen wieder heraus.
        fehler = null;
        await MerkeStand();

        if (gewaehlt == Ansicht.Tabelle && alle.Count == 0)
        {
            laeuft = true;
            fehler = await Ladehelfer.Fehlermeldung(async () => alle = await Api.Termine());
            laeuft = false;
        }
        // Und die Gegenrichtung, seit die Seite in der TABELLENansicht aufgehen kann: Dann
        // hat `OnInitializedAsync` die Jahresliste nie geholt, und die Agenda stuende leer
        // da mit dem Satz "Für 2026 sind keine Termine angelegt" - eine Auskunft, die nicht
        // stimmt.
        else if (gewaehlt == Ansicht.Agenda && !jahrGeladen)
        {
            await JahrLaden();
        }
    }

    private static string AnsichtText(Ansicht a) => a switch
    {
        Ansicht.Agenda => "Agenda",
        Ansicht.Tabelle => "Tabelle",
        _ => "Prüfen",
    };

    private static string AnsichtKennung(Ansicht a) => a switch
    {
        Ansicht.Agenda => "agenda",
        Ansicht.Tabelle => "tabelle",
        _ => "pruefung",
    };

    private void Oeffnen(TerminMitVorgaengenDto t) => Navigation.NavigateTo($"/termine/{t.Id}/bearbeiten");
}
