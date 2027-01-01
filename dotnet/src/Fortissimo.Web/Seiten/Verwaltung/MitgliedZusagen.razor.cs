using Fortissimo.Shared;
using Fortissimo.Shared.Zusagen;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class MitgliedZusagen
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    [Parameter, EditorRequired] public int MitgliedId { get; set; }

    private List<ZusageMitTerminDto> zusagen = [];
    private int jahr = DateTime.UtcNow.Year;
    private bool laeuft = true;
    private string? fehler;

    /// Die Jahre mit Zusagen, juengstes zuerst - dazu immer das laufende Jahr, damit die
    /// Voreinstellung auch dann waehlbar bleibt, wenn es noch leer ist. Das Auswahlfeld
    /// arbeitet mit int-Ids; hier ist die Id die Jahreszahl selbst.
    ///
    /// `Termin.Datum` ist ein Kalenderdatum (UTC-Mitternacht) und wird wie in
    /// `Anzeige.Tagesdatum` NICHT nach Berlin umgerechnet - sonst stuende eine Zusage in der
    /// Spalte "Datum" unter einem anderen Jahr als in diesem Filter.
    private IReadOnlyList<Auswahleintrag> Jahre =>
    [
        .. zusagen.Select(z => z.Termin.Datum.Year)
            .Append(DateTime.UtcNow.Year)
            .Distinct()
            .OrderByDescending(j => j)
            // Sortierwert -Jahr: Das `OrderByDescending` darueber allein genuegt nicht mehr,
            // seit das Auswahlfeld selbst sortiert (alphabetisch waere 2019 vor 2026).
            .Select(j => new Auswahleintrag(j, j.ToString(), -j)),
    ];

    private List<ZusageMitTerminDto> Gefiltert => [.. zusagen.Where(z => z.Termin.Datum.Year == jahr)];

    /// Ein leeres Jahresfeld darf die Liste nicht auf "gar kein Jahr" stellen - dann
    /// stuende dort nichts und niemand wuesste, warum.
    private void JahrGewaehlt(int? gewaehlt)
    {
        if (gewaehlt is { } j) jahr = j;
    }

    /// Nimmt das gemerkte Jahr aus dem Listenstand zurueck - die Gegenrichtung zu
    /// `Vorauswahl` an der Tabelle.
    ///
    /// **Nur ein waehlbares Jahr wird uebernommen.** Ein Jahr ohne Zusagen filterte die
    /// Liste leer, und das Feld daneben zeigte einen Wert, den seine Klappliste gar nicht
    /// anbietet - aus dieser Lage kaeme der Benutzer nur ueber einen anderen Weg wieder
    /// heraus. Dieselbe Nachsicht wie beim Kategoriefilter auf /dateien.
    private void JahrWiederhergestellt(string? gemerkt)
    {
        if (int.TryParse(gemerkt, out var j) && Jahre.Any(e => e.Id == j)) jahr = j;
    }

    private List<Spalte<ZusageMitTerminDto>> Spalten =>
    [
        new("Datum", z => Anzeige.Tagesdatum(z.Termin.Datum), Sortwert: z => z.Termin.Datum),
        new("Termin", z => z.Termin.Bezeichnung),
        new("Terminart", z => z.Termin.Terminart),
        new("Termin-Status", z => Zusagedarstellung.Text(z.Termin.Status)),
        new("Zusage", z => Zusagedarstellung.Text(z.Status)) { Inhalt = StatusZelle },
        new("Anwesend", z => z.Anwesend ? "Ja" : "Nein") { Inhalt = AnwesenheitsZelle },
        // KEINE Loeschspalte hier - der Knopf geht ueber `Tabelle.Zeilenaktionen` hinaus.
    ];

    protected override Task OnParametersSetAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => zusagen = await Api.MitgliedZusagen(MitgliedId));
        laeuft = false;
    }

    private RenderFragment<ZusageMitTerminDto> StatusZelle => zusage => builder =>
    {
        builder.OpenComponent<Auswahlfeld>(0);
        builder.AddAttribute(1, nameof(Auswahlfeld.Label), "Zusage");
        builder.AddAttribute(2, nameof(Auswahlfeld.Name), $"zusagestatus-{zusage.Id}");
        builder.AddAttribute(3, nameof(Auswahlfeld.Eintraege), Statuswerte);
        builder.AddAttribute(4, nameof(Auswahlfeld.Wert), (int?)zusage.Status);
        builder.AddAttribute(5, nameof(Auswahlfeld.WertChanged),
            EventCallback.Factory.Create<int?>(this, wert => StatusSetzen(zusage, wert)));
        builder.AddAttribute(6, nameof(Auswahlfeld.Pflicht), true);
        builder.CloseComponent();
    };

    private static IReadOnlyList<Auswahleintrag> Statuswerte =>
        [.. Zusagedarstellung.Alle.Select(s => new Auswahleintrag((int)s, Zusagedarstellung.Text(s)))];

    private RenderFragment<ZusageMitTerminDto> AnwesenheitsZelle => zusage => builder =>
    {
        builder.OpenComponent<MudCheckBox<bool>>(0);
        builder.AddAttribute(1, nameof(MudCheckBox<bool>.Value), zusage.Anwesend);
        builder.AddAttribute(2, nameof(MudCheckBox<bool>.Dense), true);
        // Die Beschriftung nennt den Termin: In einer Spalte lauter gleicher Kaestchen
        // waere "Anwesend" allein fuer ein Vorleseprogramm nutzlos.
        builder.AddAttribute(3, nameof(MudCheckBox<bool>.UserAttributes),
            new Dictionary<string, object?> { ["aria-label"] = $"Anwesend bei {zusage.Termin.Bezeichnung}" });
        builder.AddAttribute(4, nameof(MudCheckBox<bool>.ValueChanged),
            EventCallback.Factory.Create<bool>(this, wert => AnwesenheitSetzen(zusage, wert)));
        builder.CloseComponent();
    };

    /// Geht als `Zeilenaktionen` an die Tabelle, nicht als Spalte: Der Knopf traegt keinen
    /// Wert der Zeile, also nichts zum Suchen, Sortieren oder Drucken.
    private RenderFragment<ZusageMitTerminDto> LoeschZelle => zusage => builder =>
    {
        builder.OpenComponent<MudButton>(0);
        builder.AddAttribute(1, nameof(MudButton.Variant), Variant.Text);
        builder.AddAttribute(2, nameof(MudButton.Color), Color.Error);
        builder.AddAttribute(3, nameof(MudButton.OnClick),
            EventCallback.Factory.Create<MouseEventArgs>(this, () => Loeschen(zusage)));
        builder.AddAttribute(4, nameof(MudButton.ChildContent),
            (RenderFragment)(b => b.AddContent(0, "Löschen")));
        builder.CloseComponent();
    };

    /// Dieselbe Bauform wie `AnwesenheitSetzen` darunter - siehe den Kommentar dort zu
    /// `Task.Yield`. Ohne das optimistische Setzen und die Ruecknahme aendert sich im
    /// Fehlerzweig kein Zustand dieser Komponente: Der Renderbaum traegt vor wie nach
    /// `Wert = OFFEN`, Blazor gibt also keine DOM-Aenderung aus - waehrend MudAutocomplete
    /// seinen inneren Text laengst auf die Auswahl des Benutzers gestellt hat. Die Zelle
    /// zeigte dann dauerhaft einen Stand, den der Server nicht hat.
    private async Task StatusSetzen(ZusageMitTerminDto zusage, int? wert)
    {
        if (wert is not { } zahl) return;
        var vorher = zusage.Status;
        SetzeStatus(zusage.Id, (ZusageStatus)zahl);
        await Task.Yield();
        try
        {
            await Api.ZusageStatusSetzen(zusage.Id, (ZusageStatus)zahl);
            await Laden();
        }
        catch (Exception)
        {
            SetzeStatus(zusage.Id, vorher);
            Rueckmeldung.Fehler("Die Zusage konnte nicht gespeichert werden.");
        }
    }

    private void SetzeStatus(int zusageId, ZusageStatus status)
    {
        var stelle = zusagen.FindIndex(z => z.Id == zusageId);
        if (stelle >= 0) zusagen[stelle] = zusagen[stelle] with { Status = status };
        StateHasChanged();
    }

    /// Optimistisch umschalten und bei einem Fehler zuruecknehmen. Ein Neuladen der ganzen
    /// Liste waere hier zu grob: Das Kaestchen soll sofort reagieren, auch bei fuenfzig Zeilen.
    ///
    /// `Task.Yield` ist nicht schmueckend, sondern traegt die Ruecknahme: `StateHasChanged`
    /// stellt nur einen Rendervorgang in die Schlange. Antwortet der Server sofort - ein
    /// abgebrochener Verbindungsaufbau tut das -, laufen das optimistische Setzen und die
    /// Ruecknahme in DENSELBEN Rendervorgang, der Vergleich sieht "true vor, true nach" und
    /// laesst das Kaestchen so stehen, wie der Benutzer es geklickt hat - also falsch. Ohne
    /// diese Zeile faellt `Ein_Fehler_bei_der_Anwesenheit_nimmt_den_Haken_zurueck`.
    private async Task AnwesenheitSetzen(ZusageMitTerminDto zusage, bool anwesend)
    {
        Setze(zusage.Id, anwesend);
        await Task.Yield();
        try
        {
            await Api.AnwesenheitSetzen(zusage.TerminId, MitgliedId, anwesend);
        }
        catch (Exception)
        {
            Setze(zusage.Id, !anwesend);
            Rueckmeldung.Fehler("Die Anwesenheit konnte nicht gespeichert werden.");
        }
    }

    private void Setze(int zusageId, bool anwesend)
    {
        var stelle = zusagen.FindIndex(z => z.Id == zusageId);
        if (stelle >= 0) zusagen[stelle] = zusagen[stelle] with { Anwesend = anwesend };
        StateHasChanged();
    }

    private Task Loeschen(ZusageMitTerminDto zusage)
    {
        var wann = Anzeige.Tagesdatum(zusage.Termin.Datum);
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"Soll die Zusage zu „{zusage.Termin.Bezeichnung}“ ({wann}) wirklich entfernt werden?" },
            { x => x.Tun, () => Api.ZusageLoeschen(zusage.Id) },
            { x => x.ErfolgsMeldung, "Zusage entfernt." },
        };
        return DialogService.ZeigenUndNeuLaden("Zusage entfernen", parameter, Laden);
    }
}
