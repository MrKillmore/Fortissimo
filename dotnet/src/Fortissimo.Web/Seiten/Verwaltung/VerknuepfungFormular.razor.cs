using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Die Auswahl "Art des Datensatzes" + "welcher" fuer eine zusaetzliche Verknuepfung.
///
/// **Nicht alle erlaubten Entitaetstypen stehen hier zur Wahl.** Angeboten wird, was sich
/// als eine Liste laden und benennen laesst. Nicht dabei sind:
/// - `Einzelprobe` - sie traegt keinen Namen, nur ein Datum, und ihre Liste haengt an einer
///   Probenreihe; man muesste also erst die Reihe waehlen. Ihre Dateien haengt man an ihrer
///   eigenen Anhaengeliste an.
/// - `Spielauftrag` und `Rechnung` - beide entstehen AM Termin und tragen ihren Zweck im
///   Dateinamen; ihre PDFs erzeugt die Anwendung selbst und verknuepft sie dabei.
/// Beide Wege bleiben also offen, nur nicht ueber diesen Dialog.
public partial class VerknuepfungFormular
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    [Parameter] public int DateianhangId { get; set; }
    [Parameter] public string Dateiname { get; set; } = "";

    /// Wohin nach dem Verknuepfen und beim Abbrechen - die Dateiliste steckt in einem
    /// Dutzend Seiten.
    [Parameter, EditorRequired] public string Zurueck { get; set; } = "/dateien";

    /// Woran die Datei schon haengt - fuer den Hinweis unter der Auswahl.
    [Parameter] public IReadOnlyList<VerknuepfungZeileDto> Verknuepfungen { get; set; } = [];

    /// Die waehlbaren Arten in der Reihenfolge, in der sie im Klappfeld stehen. Der
    /// Auswahlwert ist der INDEX, nicht der Typname: `Auswahlfeld` arbeitet mit `int`.
    private static readonly (string Typ, string Beschriftung)[] Arten =
    [
        ("Mitglied", "Mitglied"),
        ("Termin", "Termin"),
        ("Kunde", "Kunde"),
        ("Musikstueck", "Musikstück"),
        ("Ausruestungsgegenstand", "Ausrüstung"),
        ("Instrumententyp", "Instrument"),
        ("Probenreihe", "Probenreihe"),
        ("Terminart", "Terminart"),
        ("Vereinsdaten", "Vereinsdaten"),
    ];

    private static IReadOnlyList<Auswahleintrag> Typen =>
        [.. Arten.Select((a, i) => new Auswahleintrag(i, a.Beschriftung))];

    private int? typIndex;
    private int? entityId;
    private IReadOnlyList<Auswahleintrag> eintraege = [];
    private bool laeuft;
    private string? fehler;

    private IReadOnlyList<string> Vorhandene =>
        [.. Verknuepfungen.Select(v => Arten.FirstOrDefault(a => a.Typ == v.EntityType).Beschriftung ?? v.EntityType)
            .Distinct()];

    private async Task TypGewaehlt(int? index)
    {
        typIndex = index;
        entityId = null;
        eintraege = [];
        if (index is not { } i || i < 0 || i >= Arten.Length) return;

        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => eintraege = await LadeEintraege(Arten[i].Typ));
        laeuft = false;
    }

    /// Je Art die Liste ihrer Datensaetze, als Id plus Anzeigename. Ein Ausruestungsstueck
    /// hat keinen Namen - dort treten Typ und Inventarnummer an seine Stelle, wie im
    /// Dateibrowser.
    private async Task<IReadOnlyList<Auswahleintrag>> LadeEintraege(string typ) => typ switch
    {
        "Mitglied" => [.. (await Api.Mitglieder()).Select(m => new Auswahleintrag(m.Id, $"{m.Nachname}, {m.Vorname}"))],
        "Termin" => [.. (await Api.Termine()).Select(t => new Auswahleintrag(t.Id, $"{Common.Anzeige.Tagesdatum(t.Datum)} – {t.Bezeichnung}"))],
        "Kunde" => [.. (await Api.Kunden()).Select(k => new Auswahleintrag(k.Id, k.Name))],
        "Musikstueck" => [.. (await Api.Musikstuecke()).Select(s => new Auswahleintrag(s.Id, s.Titel))],
        "Ausruestungsgegenstand" => await Ausruestung(),
        "Instrumententyp" => [.. (await Api.Instrumententypen()).Select(i => new Auswahleintrag(i.Id, i.Wert))],
        "Probenreihe" => [.. (await Api.Probenreihen()).Select(p => new Auswahleintrag(p.Id, p.Wert))],
        "Terminart" => [.. (await Api.Terminarten()).Select(a => new Auswahleintrag(a.Id, a.Wert))],
        // Vereinsdaten gibt es genau einmal - eine Auswahl mit einem Eintrag, damit der
        // Ablauf derselbe bleibt statt eines Sonderfalls in der Oberflaeche.
        "Vereinsdaten" => [new Auswahleintrag((await Api.Vereinsdaten()).Id, "Vereinsdaten")],
        _ => [],
    };

    private async Task<IReadOnlyList<Auswahleintrag>> Ausruestung()
    {
        var typen = await Api.Stammdaten("ausruestungstypen", auchInaktive: true);
        return [.. (await Api.Ausruestungsgegenstaende()).Select(g =>
        {
            var art = typen.FirstOrDefault(t => t.Id == g.AusruestungstypId)?.Wert ?? "Ausrüstung";
            var kennung = string.IsNullOrWhiteSpace(g.Inventarnummer) ? $"#{g.Id}" : g.Inventarnummer;
            return new Auswahleintrag(g.Id, $"{art} ({kennung})");
        })];
    }

    private async Task<bool> Speichern()
    {
        if (typIndex is not { } i || entityId is not { } id)
        {
            fehler = "Bitte Art und Datensatz auswählen.";
            return false;
        }

        try
        {
            await Api.DateianhangVerknuepfen(DateianhangId, Arten[i].Typ, id);
            Navigation.NavigateTo(Zurueck);
            return true;
        }
        catch (ApiFehler e)
        {
            // Der Server antwortet mit 409, wenn die Verknuepfung schon besteht - seine
            // Meldung sagt das in einem Satz und ist besser als eine eigene Formulierung.
            fehler = e.Message;
            return false;
        }
    }
}
