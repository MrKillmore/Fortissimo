using Fortissimo.Shared.Ausruestungsgegenstaende;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Kunden;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Musikstuecke;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Shared.Termine;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Dateien
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    /// Voll qualifiziert UND anders benannt: Die SEITE heisst ebenfalls `Dateien`. Der Typ
    /// braucht die Qualifizierung (sonst loeste `Dateien` auf die Seite selbst auf), der
    /// NAME aber auch - ein Member darf in C# nicht so heissen wie seine umschliessende
    /// Klasse (CS0542). `Dateidienst` sagt ausserdem, was er ist: der JS-Interop-Dienst
    /// zum Speichern einer Datei im Browser.
    [Inject] private Fortissimo.Web.Bausteine.Dateien Dateidienst { get; set; } = null!;

    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private List<DateianhangDto> dateien = [];
    private List<StammdatenWertDto> kategorien = [];
    private List<MitgliedDto> mitglieder = [];
    private List<MusikstueckDto> musikstuecke = [];
    private List<AusruestungsgegenstandDto> gegenstaende = [];
    private List<StammdatenWertDto> ausruestungstypen = [];
    private List<TerminMitVorgaengenDto> termine = [];
    private List<KundeDto> kunden = [];
    private List<Fortissimo.Shared.Probenreihen.ProbenreiheDto> probenreihen = [];
    private List<Fortissimo.Shared.Terminarten.TerminartDto> terminarten = [];
    private List<Fortissimo.Shared.Instrumententypen.InstrumententypDto> instrumententypen = [];

    private int? filterId;

    /// Die markierten Zeilen. **Nicht `readonly`, und nie an Ort und Stelle geaendert** -
    /// `MudTable<T>.SelectedItems` prueft beim Setzen Referenzgleichheit und reicht im
    /// Rueckruf dieselbe Instanz zurueck, die es bekommen hat; ein `Clear()` darauf leerte
    /// die Menge, ueber die es gleich darauf laeuft. Dieselbe Falle wie in
    /// `NachrichtVerfassen`, dort ausfuehrlich beschrieben.
    private HashSet<DateianhangDto> auswahl = [];

    private bool laeuft = true;
    private string? fehler;

    private IReadOnlyList<Auswahleintrag> Kategorien =>
        Auswahleintrag.Aus(kategorien, filterId, k => k.Id, k => k.Aktiv, k => k.Wert, k => k.Sortierung);

    private IReadOnlyList<DateianhangDto> Gefiltert =>
        filterId is { } k ? [.. dateien.Where(d => d.KategorieId == k)] : dateien;

    private string KategorieText(DateianhangDto d) =>
        kategorien.FirstOrDefault(k => k.Id == d.KategorieId)?.Wert ?? "–";

    /// Loest die Entitaetsbezuege einer Datei in Anzeigenamen auf. Seit v3.1.0 koennen es
    /// MEHRERE sein - eine Rechnung haengt am Vorgang und beim Kunden -, deshalb durch
    /// Komma getrennt statt eines einzelnen Textes. Keine Verknuepfung heisst "Allgemein":
    /// der freie Ablagebereich.
    private string VerknuepfungText(DateianhangDto d) =>
        d.Verknuepfungen.Count == 0 ? "Allgemein" : string.Join(", ", d.Verknuepfungen.Select(Bezeichnung));

    /// Eine nicht gefundene Id ergibt "Mitglied #4" statt einer Luecke - der Datensatz kann
    /// geloescht worden sein, die Datei ist trotzdem noch da.
    private string Bezeichnung(VerknuepfungZeileDto v) => v.EntityType switch
    {
        "Mitglied" => mitglieder.FirstOrDefault(m => m.Id == v.EntityId) is { } m
            ? $"Mitglied: {m.Vorname} {m.Nachname}"
            : $"Mitglied #{v.EntityId}",
        "Musikstueck" => musikstuecke.FirstOrDefault(s => s.Id == v.EntityId) is { } s
            ? $"Musikstück: {s.Titel}"
            : $"Musikstück #{v.EntityId}",
        "Ausruestungsgegenstand" => Ausruestungstext(v),
        "Termin" => termine.FirstOrDefault(t => t.Id == v.EntityId) is { } t
            ? $"Termin: {t.Bezeichnung}"
            : $"Termin #{v.EntityId}",
        "Kunde" => kunden.FirstOrDefault(k => k.Id == v.EntityId) is { } k
            ? $"Kunde: {k.Name}"
            : $"Kunde #{v.EntityId}",
        "Probenreihe" => probenreihen.FirstOrDefault(p => p.Id == v.EntityId) is { } p
            ? $"Probenreihe: {p.Wert}"
            : $"Probenreihe #{v.EntityId}",
        "Terminart" => terminarten.FirstOrDefault(a => a.Id == v.EntityId) is { } a
            ? $"Terminart: {a.Wert}"
            : $"Terminart #{v.EntityId}",
        "Instrumententyp" => instrumententypen.FirstOrDefault(i => i.Id == v.EntityId) is { } i
            ? $"Instrument: {i.Wert}"
            : $"Instrument #{v.EntityId}",
        // Einzelprobe, Vereinsdaten, Spielauftrag und Rechnung ohne eigene Nachschlageliste:
        // Eine Einzelprobe traegt keinen Namen (nur ein Datum, und ihre Liste haengt an einer
        // Reihe), Vereinsdaten gibt es genau einmal, und die beiden Vorgaenge tragen ihren
        // Zweck schon im Dateinamen. Den Typ samt Nummer zu zeigen ist hier ehrlicher, als
        // sechs weitere Listen zu laden.
        "Einzelprobe" => $"Einzelprobe #{v.EntityId}",
        "Vereinsdaten" => "Vereinsdaten",
        "Spielauftrag" => $"Spielauftrag #{v.EntityId}",
        "Rechnung" => $"Rechnung #{v.EntityId}",
        _ => $"{v.EntityType} #{v.EntityId}",
    };

    /// Ein Ausruestungsgegenstand hat keinen eigenen Namen - er ist "eine Jacke" und wird
    /// ueber seinen Typ und seine Inventarnummer kenntlich. Ohne Inventarnummer tritt die
    /// Id an ihre Stelle, damit zwei Jacken unterscheidbar bleiben.
    private string Ausruestungstext(VerknuepfungZeileDto v)
    {
        if (gegenstaende.FirstOrDefault(g => g.Id == v.EntityId) is not { } g)
            return $"Ausrüstung #{v.EntityId}";
        var typ = ausruestungstypen.FirstOrDefault(t => t.Id == g.AusruestungstypId)?.Wert ?? "Ausrüstung";
        var kennung = string.IsNullOrWhiteSpace(g.Inventarnummer) ? $" #{g.Id}" : $" ({g.Inventarnummer})";
        return $"Ausrüstung: {typ}{kennung}";
    }

    /// Fuenf sichtbare und sieben verborgene Spalten - zusammen alle Felder von
    /// `DateianhangDto`. `KategorieId` und `EntityType`/`EntityId` stehen trotz ihrer
    /// sichtbaren Aufloesung als eigene Spalten da: Die Aufloesung zeigt den Namen, die
    /// Spalte den Schluessel - und genau danach sucht man, wenn eine Verknuepfung nicht
    /// stimmt. `StorageKey`, der Schluessel im Objektspeicher, steht verborgen zur
    /// Verfuegung, weil ein fehlendes Objekt im Speicher sonst nur durch einen
    /// fehlschlagenden Download auffiele.
    ///
    /// Dateiname, Kategoriename und Verknuepfung sind SICHTBARE Spalten, und `Tabelle`
    /// sucht ueber den Text der sichtbaren Spalten - kein `ImmerSuchen` noetig.
    private List<Spalte<DateianhangDto>> Spalten =>
    [
        new("Dateiname", d => d.Dateiname),
        new("Kategorie", KategorieText),
        new("Verknüpft mit", VerknuepfungText),
        new("Größe", d => Dateigroesse.Text(d.GroesseBytes), Sortwert: d => d.GroesseBytes),
        new("Hochgeladen am", d => Anzeige.Zeitpunkt(d.HochgeladenAm), Sortwert: d => d.HochgeladenAm),
        new("Id", d => d.Id.ToString(), StandardVerborgen: true, Sortwert: d => d.Id),
        new("MIME-Typ", d => d.MimeType, StandardVerborgen: true),
        new("Speicherschlüssel", d => d.StorageKey, StandardVerborgen: true),
        // Die rohen Schluessel hinter der Aufloesung - danach sucht man, wenn eine
        // Verknuepfung nicht stimmt. Seit v3.1.0 koennen es mehrere sein, deshalb als Liste.
        new("Entitätstyp", d => d.Verknuepfungen.Count == 0 ? "–" : string.Join(", ", d.Verknuepfungen.Select(v => v.EntityType)),
            StandardVerborgen: true),
        new("Entitäts-Id", d => d.Verknuepfungen.Count == 0 ? "–" : string.Join(", ", d.Verknuepfungen.Select(v => v.EntityId)),
            StandardVerborgen: true),
        new("Kategorie-Id", d => d.KategorieId.ToString(), StandardVerborgen: true, Sortwert: d => d.KategorieId),
        new("Hochgeladen von", d => d.HochgeladenVonUserId?.ToString() ?? "–", StandardVerborgen: true,
            Sortwert: d => d.HochgeladenVonUserId),
    ];

    protected override Task OnInitializedAsync() => Laden();

    /// Die Dateiliste ist die HAUPTliste - ihr Ausfall gehoert gemeldet und laeuft deshalb
    /// nackt in `Fehlermeldung`. Die Aufloeselisten laufen unter `Notfalls`: Faellt eine
    /// aus, steht in der Spalte "Verknüpft mit" "Mitglied #4" statt "Mitglied: Anna
    /// Meier" - genau das, was die Aufloesung fuer eine unbekannte Id ohnehin tut.
    ///
    /// Einzige Ausnahme: `dateikategorien`. Sie speist NICHT nur die Spalte, sondern auch
    /// das Filterfeld - faellt sie aus, bietet das Feld stumm nichts an. Deshalb laeuft
    /// sie MIT im Hauptblock: ihr Ausfall meldet sich.
    ///
    /// NACHEINANDER, nicht `Task.WhenAll`: Acht gleichzeitige Api-Aufrufe teilen sich
    /// EINEN HttpClient mit EINEM Autorisierungs-Handler, der bei abgelaufenem Token
    /// erneuert - acht gleichzeitige 401 loesten acht gleichzeitige Erneuerungen aus. Wer
    /// es aendern will, misst zuerst, wie sich `Auth/` bei gleichzeitigen 401 verhaelt.
    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            dateien = await Api.Dateianhaenge(null, null);
            kategorien = await Api.Stammdaten("dateikategorien");
        });
        // Faellt die Hauptliste (oder die Kategorien) aus, zeigt die Seite nur noch eine
        // Fehlermeldung - dann sind die neun Aufloeselisten neun sinnlose Runden, im
        // Ausfallfall womoeglich neun Zeitueberschreitungen, die der Benutzer abwartet,
        // ehe er die Meldung ueberhaupt sieht.
        if (fehler is not null)
        {
            laeuft = false;
            return;
        }
        mitglieder = await Ladehelfer.Notfalls(Api.Mitglieder());
        musikstuecke = await Ladehelfer.Notfalls(Api.Musikstuecke());
        gegenstaende = await Ladehelfer.Notfalls(Api.Ausruestungsgegenstaende());
        ausruestungstypen = await Ladehelfer.Notfalls(Api.Stammdaten("ausruestungstypen"));
        termine = await Ladehelfer.Notfalls(Api.Termine());
        kunden = await Ladehelfer.Notfalls(Api.Kunden());
        probenreihen = await Ladehelfer.Notfalls(Api.Probenreihen());
        terminarten = await Ladehelfer.Notfalls(Api.Terminarten());
        instrumententypen = await Ladehelfer.Notfalls(Api.Instrumententypen());
        laeuft = false;
    }

    private void FilterGewaehlt(int? wert) => filterId = wert;

    /// Nimmt die gemerkte Kategorie aus dem Listenstand zurueck - die Gegenrichtung zu
    /// `Vorauswahl` an der Tabelle.
    ///
    /// Ein unlesbarer Wert (Rest aus einer frueheren Fassung, inzwischen geloeschte
    /// Kategorie) wird zu "alle Kategorien", nicht zu einem Absturz und nicht zu einer
    /// leeren Liste: dieselbe Nachsicht, die `Tabelle` bei Sortierspalte und Zeilenzahl
    /// uebt. Eine Kategorie, die es nicht mehr gibt, filterte sonst stumm alles weg.
    private void FilterWiederhergestellt(string? wert) =>
        filterId = int.TryParse(wert, out var id) && kategorien.Any(k => k.Id == id) ? id : null;

    /// Ein Klick auf die Zeile oeffnet die METADATEN, nicht die Datei (Befund B-02).
    ///
    /// Vorher tat der Zeilenklick dasselbe wie der Anzeigen-Knopf daneben - damit war der
    /// Knopf sinnlos, und die Metadaten waren ueberhaupt nicht erreichbar. Anzeigen,
    /// Herunterladen und Loeschen haben ihre eigenen Knoepfe; die Zeile selbst fuehrt
    /// dorthin, wo man etwas aendern kann.
    private void Oeffnen(DateianhangDto d) =>
        Navigation.NavigateTo($"/dateien/{d.Id}/bearbeiten?zurueck=%2Fdateien");

    private Task Herunterladen(DateianhangDto d) => Dateidienst.Herunterladen(Api, Rueckmeldung, d);

    private Task Loeschen(DateianhangDto d)
    {
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"Soll „{d.Dateiname}“ wirklich gelöscht werden? Das kann nicht rückgängig gemacht werden." },
            { x => x.Tun, () => Api.DateianhangLoeschen(d.Id) },
            { x => x.ErfolgsMeldung, "Datei gelöscht." },
        };
        return DialogService.ZeigenUndNeuLaden($"„{d.Dateiname}“ löschen", parameter, Laden);
    }

    /// Uebernimmt die Auswahl der Tabelle - die **Referenz**, nicht deren Inhalt.
    private void AuswahlGeaendert(HashSet<DateianhangDto> gewaehlt) => auswahl = gewaehlt;

    /// Setzt bei allen markierten Dateien dieselbe Kategorie.
    ///
    /// Vorbelegt ist der aktuelle **Filter**, sofern einer gesetzt ist: Wer die Kategorie
    /// "Noten" offen hat, sortiert am ehesten VON dort weg - und selbst dann ist der Wert
    /// nur ein Vorschlag, den der Dialog sichtbar zeigt. Ohne Filter bleibt das Feld leer
    /// und der Knopf gesperrt, statt etwas zu raten.
    private Task KategorieSammelAendern()
    {
        var ids = auswahl.Select(d => d.Id).ToList();
        var parameter = new DialogParameters<SammelwahlDialog>
        {
            { x => x.Frage, $"Für {Anzahlsatz(ids.Count)} eine neue Kategorie setzen:" },
            { x => x.Beschriftung, "Kategorie" },
            { x => x.Eintraege, Auswahleintrag.Aus(kategorien, filterId, k => k.Id, k => k.Aktiv, k => k.Wert, k => k.Sortierung) },
            { x => x.Vorbelegung, filterId },
            { x => x.KnopfText, "Kategorie setzen" },
            { x => x.Tun, (int kategorieId) => Api.DateianhaengeKategorieSetzen(ids, kategorieId) },
            { x => x.ErfolgsMeldung, $"{Anzahlsatz(ids.Count)} umsortiert." },
        };
        return DialogService.ZeigenUndNeuLaden("Kategorie ändern", parameter, NachSammelaktion);
    }

    /// Loescht alle markierten Dateien - ein Vorgang, eine Rueckfrage, ein Protokolleintrag.
    private Task SammelLoeschen()
    {
        var ids = auswahl.Select(d => d.Id).ToList();
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"Sollen {Anzahlsatz(ids.Count)} wirklich gelöscht werden? Das kann nicht rückgängig gemacht werden." },
            { x => x.Tun, () => Api.DateianhaengeLoeschen(ids) },
            { x => x.ErfolgsMeldung, $"{Anzahlsatz(ids.Count)} gelöscht." },
        };
        return DialogService.ZeigenUndNeuLaden($"{Anzahlsatz(ids.Count)} löschen", parameter, NachSammelaktion);
    }

    /// Ab wie vielen Dateien vor dem Sammel-Download nachgefragt wird.
    ///
    /// Es gibt kein Sammelpaket und keinen Reissverschluss - jede Datei kommt einzeln, also
    /// gibt es auch je Datei ein Speichern im Browser. Chrome fragt ab der zweiten Datei
    /// einer Seite einmal nach ("mehrere Dateien herunterladen?") und bricht stillschweigend
    /// ab, wenn der Benutzer ablehnt. Zwanzig ist die Grenze, ab der ein versehentliches
    /// "alle markieren" teuer wird; darunter ist eine Rueckfrage nur im Weg.
    private const int SammelDownloadRueckfrageAb = 20;

    /// Laedt alle markierten Dateien herunter - eine nach der anderen.
    ///
    /// **Nacheinander, nicht gleichzeitig**: Jeder Download geht als eigene Anfrage durch
    /// denselben HttpClient mit demselben Autorisierungs-Handler; vierzig gleichzeitige
    /// Anfragen mit abgelaufenem Token loesten vierzig gleichzeitige Erneuerungen aus -
    /// dieselbe Ueberlegung wie beim Laden der Nebenlisten oben.
    ///
    /// Eine Datei, die es nicht mehr gibt, bricht den Lauf NICHT ab: Der Rest wird geholt,
    /// und am Ende steht, wie viele es waren. Hier ist ein Teilerfolg richtig - anders als
    /// beim Loeschen laesst sich ein fehlender Download folgenlos wiederholen.
    private async Task SammelHerunterladen()
    {
        var gewaehlte = auswahl.OrderBy(d => d.Dateiname).ToList();
        if (gewaehlte.Count >= SammelDownloadRueckfrageAb)
        {
            var parameter = new DialogParameters<RueckfrageDialog>
            {
                { x => x.Frage, $"{Anzahlsatz(gewaehlte.Count)} werden einzeln heruntergeladen. Der Browser fragt dabei möglicherweise noch einmal nach." },
                { x => x.Tun, () => LadeNacheinander(gewaehlte) },
                { x => x.ErfolgsMeldung, "Herunterladen abgeschlossen." },
                { x => x.KnopfText, "Herunterladen" },
            };
            await DialogService.ShowAsync<RueckfrageDialog>($"{Anzahlsatz(gewaehlte.Count)} herunterladen", parameter);
            return;
        }

        await LadeNacheinander(gewaehlte);
        Rueckmeldung.Erfolg($"{Anzahlsatz(gewaehlte.Count)} heruntergeladen.");
    }

    /// **Nicht ueber `Dateidownload.Herunterladen`**, obwohl der Einzelknopf in der Zeile
    /// genau das tut: Jener Helfer faengt selbst und meldet je Datei "Die Datei konnte
    /// nicht heruntergeladen werden." - bei vierzig Dateien waeren das vierzig Meldungen
    /// uebereinander. Hier wird gezaehlt und EINMAL gemeldet. Geholt und gespeichert wird
    /// mit denselben zwei Aufrufen, die auch dort stehen.
    private async Task LadeNacheinander(List<DateianhangDto> gewaehlte)
    {
        var fehlgeschlagen = 0;
        foreach (var datei in gewaehlte)
        {
            try
            {
                var inhalt = await Api.DateianhangInhalt(datei.Id);
                await Dateidienst.Speichere(datei.Dateiname, inhalt, datei.MimeType);
            }
            catch (Exception)
            {
                fehlgeschlagen++;
            }
        }

        if (fehlgeschlagen > 0)
            Rueckmeldung.Fehler($"{fehlgeschlagen} von {gewaehlte.Count} Dateien konnten nicht heruntergeladen werden.");
    }

    /// Nach einer Sammelaktion: Die Markierung ist verbraucht - was geloescht wurde, gibt es
    /// nicht mehr, und was umsortiert wurde, faellt womoeglich aus dem Filter. Eine
    /// stehenbleibende Markierung zeigte auf Zeilen, die der Benutzer nicht mehr sieht.
    ///
    /// **Eine neue Menge, kein `Clear()`** - siehe den Kommentar an `auswahl`.
    private async Task NachSammelaktion()
    {
        auswahl = [];
        await Laden();
    }

    /// "1 Datei" / "12 Dateien" - der Baustein, aus dem Rueckfrage, Titel und
    /// Erfolgsmeldung gebaut sind. Ohne ihn stuende dort "1 Dateien".
    private static string Anzahlsatz(int anzahl) => anzahl == 1 ? "1 Datei" : $"{anzahl} Dateien";
}
