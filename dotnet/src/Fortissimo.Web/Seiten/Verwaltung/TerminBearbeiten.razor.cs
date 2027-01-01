using Fortissimo.Shared;
using Fortissimo.Shared.Kunden;
using Fortissimo.Shared.Termine;
using Fortissimo.Shared.Zusagen;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class TerminBearbeiten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    /// <summary>The address of the list of appointments.</summary>
    private const string Terminliste = "/termine";

    /// <summary>Gets or sets the page to return to, as written in the address.</summary>
    [SupplyParameterFromQuery(Name = "zurueck")] public string? Zurueck { get; set; }

    /// <summary>Gets the target of the back link; only pages of the statistics are accepted.</summary>
    private string Rueckweg =>
        Zurueck?.StartsWith("/statistik/", StringComparison.Ordinal) == true ? Zurueck : Terminliste;

    private TerminDto? termin;
    private List<KundeDto> kunden = [];
    private ZusageZahlenDto zusageZahlen = new(0, 0, 0);

    /// Ob und was beim Loeschen mit verschwindet. `null`, wenn die Auskunft ausfiel - dann fehlt
    /// der Loeschen-Knopf, statt ins Leere zu greifen.
    private TerminLoeschVorschauDto? loeschvorschau;
    private int dateiAnzahl;
    private bool laeuft = true;
    private string? fehler;

    /// Der gewaehlte Reiter - siehe den Kommentar an der Reiterleiste in TerminBearbeiten.razor.
    private int panelIndex;

    /// Datum, Uhrzeit am Auftrittsort, Auftrittsort und Kundenname - was gesetzt ist, mit
    /// Mittelpunkten getrennt. `null`, wenn nichts davon steht, damit der Seitenkopf die
    /// Zeile ganz weglaesst.
    private string? Kopfzeile
    {
        get
        {
            if (termin is not { } t) return null;
            List<string> teile = [Anzeige.Tagesdatum(t.Datum)];
            if (t.AuftrittsortUhrzeit is { Length: > 0 } zeit) teile.Add($"{zeit} Uhr");
            if (t.Auftrittsort is { Length: > 0 } ort) teile.Add(ort);
            var kundenName = t.KundeId is { } id ? kunden.FirstOrDefault(k => k.Id == id)?.Name : t.KundeName;
            if (kundenName is not null) teile.Add(kundenName);
            return string.Join(" · ", teile);
        }
    }

    private static Color Ton(TerminStatus status) => status switch
    {
        TerminStatus.BESTAETIGT => Color.Success,
        TerminStatus.STORNIERT => Color.Error,
        TerminStatus.DURCHGEFUEHRT or TerminStatus.ABGESCHLOSSEN => Color.Default,
        _ => Color.Warning,
    };

    /// OnParametersSetAsync, nicht OnInitializedAsync - dieselbe Begruendung wie bei
    /// KundeBearbeiten: Ein Wechsel des Routenparameters laesst die Komponente stehen.
    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            // Keine der vier Abfragen haengt von einer anderen ab. Der Termin selbst ist die
            // Hauptauskunft und ausdruecklich NICHT ueber `Notfalls` geschuetzt - ohne ihn
            // gibt es nichts zu zeigen. Die drei uebrigen sind blosse AUSKUENFTE (Kundenname
            // im Untertitel, Zaehler an Marke und Reiter): Faellt eine aus, fehlt eine
            // Angabe, und die Seite bleibt bedienbar. Die Nachschlagelisten des FORMULARS
            // liegen bewusst in TerminFormular und melden dort ihren Ausfall.
            var terminAufgabe = Api.Termin(Id);
            var kundenAufgabe = Ladehelfer.Notfalls(Api.Kunden());
            var zusagenAufgabe = Ladehelfer.Notfalls(Api.TerminZusagen(Id));
            var dateienAufgabe = Ladehelfer.Notfalls(Api.Dateianhaenge("Termin", Id));
            var loeschAufgabe = Ladehelfer.NotfallsNichts(Api.TerminLoeschvorschau(Id));

            await Task.WhenAll(terminAufgabe, kundenAufgabe, zusagenAufgabe, dateienAufgabe, loeschAufgabe);

            termin = await terminAufgabe;
            kunden = await kundenAufgabe;
            SetzeZahlen(await zusagenAufgabe);
            dateiAnzahl = (await dateienAufgabe).Count;
            loeschvorschau = await loeschAufgabe;
        });
        laeuft = false;
    }

    /// Der Zusagen-Reiter meldet jede Aenderung - Kopf und Reiterzaehler ziehen nach, ohne
    /// dass die ganze Seite neu laedt. Ueber `Notfalls`, weil ein Ausfall der Zaehler die
    /// Seite nicht unbrauchbar macht: Die Zahlen blieben auf dem alten Stand.
    private async Task ZahlenLaden()
    {
        var zusagen = await Ladehelfer.Notfalls(Api.TerminZusagen(Id));
        SetzeZahlen(zusagen);
        StateHasChanged();
    }

    private void SetzeZahlen(IReadOnlyList<ZusageDto> zusagen) => zusageZahlen = new ZusageZahlenDto(
        zusagen.Count,
        zusagen.Count(z => z.Status == ZusageStatus.ZUGESAGT),
        zusagen.Count(z => z.Status == ZusageStatus.OFFEN));
    /// Legt denselben Termin ein Jahr spaeter noch einmal an - als Vorschlag.
    ///
    /// **Mit Rueckfrage, und das hat einen Grund:** Ein versehentlicher Klick legte einen
    /// Termin an, der erst wieder geloescht werden muesste. Die Rueckfrage nennt zugleich das Zieldatum - es folgt dem
    /// WOCHENTAG, nicht dem Kalendertag, und das rechnet niemand im Kopf nach.
    ///
    /// Das Datum rechnet `Folgetermin` aus `Fortissimo.Shared` - dieselbe Regel, die der
    /// Server beim Anlegen anwendet. Zwei Rechnungen an zwei Orten liefen auseinander,
    /// sobald eine davon angefasst wird.
    private Task Kopieren()
    {
        if (termin is not { } t) return Task.CompletedTask;

        var ziel = Folgetermin.ImNaechstenJahr(t.Datum);
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"„{t.Bezeichnung}“ auf {Anzeige.TagesdatumLang(ziel)} kopieren? "
                + "Der neue Termin ist zunächst nur angefragt; Zusagen werden nicht übernommen." },
            { x => x.Tun, () => Kopie(t.Id) },
            { x => x.ErfolgsMeldung, "Termin kopiert." },
            { x => x.KnopfText, "Kopieren" },
            // Zerstoererisch nein: Die Kopie vernichtet nichts - ein roter Knopf unter
            // "Termin kopieren?" warnte vor einer Gefahr, die es nicht gibt.
            { x => x.Zerstoererisch, false },
        };
        // Nicht ueber `ZeigenUndNeuLaden`: Danach ist nicht DIESE Seite neu zu laden,
        // sondern eine andere zu oeffnen - das erledigt `Kopie` selbst.
        return DialogService.ShowAsync<RueckfrageDialog>("Ins nächste Jahr kopieren", parameter);
    }

    /// Legt die Kopie an und springt hinein. Wirft der Aufruf, faengt ihn der
    /// `RueckfrageDialog` und laesst sich mit der Servermeldung offen - deshalb steht hier
    /// kein eigenes try.
    private async Task Kopie(int id)
    {
        var neuer = await Api.TerminKopieren(id);
        Navigation.NavigateTo($"/termine/{neuer.Id}/bearbeiten");
    }

    /// <summary>
    /// Löscht den Termin nach einer Rückfrage, die nennt, was mit verschwindet.
    /// </summary>
    /// <remarks>
    /// Die Vorschau wird beim Klick frisch geholt und nicht aus dem Seitenstand genommen:
    /// Eine Rechnung, die inzwischen im Abrechnungsreiter entstand, sperrt das Löschen,
    /// ohne dass die Seite es bemerkt hätte. Dann steht der Grund in der Meldung, und der
    /// Knopf verschwindet.
    /// </remarks>
    /// <returns>Eine Task, die den asynchronen Vorgang darstellt.</returns>
    private async Task Loeschen()
    {
        if (termin is not { } t) return;

        TerminLoeschVorschauDto frisch;
        try
        {
            frisch = await Api.TerminLoeschvorschau(t.Id);
        }
        catch (Exception e) when (e is ApiFehler or HttpRequestException)
        {
            Rueckmeldung.Fehler(e is ApiFehler ? e.Message : "Das Löschen lässt sich gerade nicht prüfen. Bitte später noch einmal versuchen.");
            return;
        }

        loeschvorschau = frisch;
        if (!frisch.Loeschbar)
        {
            Rueckmeldung.Fehler(frisch.Sperrgrund ?? "Der Termin kann nicht gelöscht werden.");
            return;
        }

        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, LoeschFrage(t, frisch) },
            { x => x.Tun, () => Api.TerminLoeschen(t.Id) },
            { x => x.ErfolgsMeldung, "Termin gelöscht." },
            { x => x.KnopfText, "Termin löschen" },
        };
        // Danach gibt es diese Seite nicht mehr - zurück in die Liste statt neu zu laden.
        await DialogService.ZeigenUndNeuLaden("Termin löschen", parameter, () =>
        {
            Navigation.NavigateTo("/termine");
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// Formuliert die Rückfrage: welcher Termin, was mit verschwindet und dass es endgültig ist.
    /// </summary>
    /// <param name="t">Der Termin.</param>
    /// <param name="vorschau">Die Auskunft des Servers über den Umfang.</param>
    /// <returns>Die Frage als ein Text.</returns>
    private static string LoeschFrage(TerminDto t, TerminLoeschVorschauDto vorschau)
    {
        var dabei = new List<string>();
        if (vorschau.Zusagen > 0) dabei.Add(vorschau.Zusagen == 1 ? "1 Zusage" : $"{vorschau.Zusagen} Zusagen");
        if (vorschau.Anwesenheiten > 0) dabei.Add(vorschau.Anwesenheiten == 1 ? "1 Anwesenheit" : $"{vorschau.Anwesenheiten} Anwesenheiten");
        if (vorschau.HatSpielauftrag) dabei.Add("der Spielauftrag");
        if (vorschau.Dateien > 0) dabei.Add(vorschau.Dateien == 1 ? "1 Datei" : $"{vorschau.Dateien} Dateien");

        var frage = $"„{t.Bezeichnung}“ am {Anzeige.Tagesdatum(t.Datum)} wirklich löschen?";
        if (dabei.Count > 0) frage += $" Mit dem Termin werden auch gelöscht: {string.Join(", ", dabei)}.";
        return frage + " Das kann nicht rückgängig gemacht werden.";
    }
}
