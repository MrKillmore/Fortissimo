using Fortissimo.Shared.Kunden;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class KundeBearbeiten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    /// <summary>The appointments that block the deletion, shown after a click on the delete button.</summary>
    private List<KundeOffenerTerminDto> offeneTermine = [];

    private KundeDto? kunde;
    private bool laeuft = true;
    private string? fehler;

    /// Der gewaehlte Reiter, ueber das Blaettern zum naechsten Kunden hinweg - siehe den
    /// Kommentar an der Reiterleiste in KundeBearbeiten.razor.
    private int panelIndex;

    /// Als Methodengruppe, nicht als Lambda im Markup - dieselbe Falle wie bei
    /// Tabelle.Kennung (CS8917).
    private static string ZielFuer(int id) => $"/kunden/{id}/bearbeiten";

    private async Task<IReadOnlyList<int>> AlleKennungen() => [.. (await Api.Kunden()).Select(k => k.Id)];

    /// OnParametersSetAsync, nicht OnInitializedAsync: Ein Klick auf "nächster Eintrag"
    /// wechselt nur den Routenparameter, die Komponente bleibt dieselbe.
    protected override async Task OnParametersSetAsync()
    {
        laeuft = true;
        offeneTermine = [];
        kunde = null;
        fehler = await Ladehelfer.Fehlermeldung(async () => kunde = await Api.Kunde(Id));
        laeuft = false;
    }

    /// <summary>
    /// Deletes the customer after a question, or lists the appointments that block the deletion.
    /// </summary>
    /// <remarks>The preview is fetched on the click, so it reflects the current appointments.</remarks>
    /// <returns>A task that represents the asynchronous operation.</returns>
    private async Task Loeschen()
    {
        if (kunde is not { } k) return;

        KundeLoeschVorschauDto vorschau;
        try
        {
            vorschau = await Api.KundeLoeschvorschau(k.Id);
        }
        catch (Exception e) when (e is ApiFehler or HttpRequestException)
        {
            Rueckmeldung.Fehler(e is ApiFehler ? e.Message : "Das Löschen lässt sich gerade nicht prüfen. Bitte später noch einmal versuchen.");
            return;
        }

        // Wer inzwischen weitergeblättert hat, bekommt keine Rückfrage zum vorigen Kunden.
        if (k.Id != Id) return;

        offeneTermine = vorschau.OffeneTermine;
        if (!vorschau.Loeschbar) return;

        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, LoeschFrage(k, vorschau) },
            { x => x.Tun, () => Api.KundeLoeschen(k.Id) },
            { x => x.ErfolgsMeldung, "Kunde gelöscht." },
            { x => x.KnopfText, "Kunde löschen" },
        };
        await DialogService.ZeigenUndNeuLaden("Kunde löschen", parameter, () =>
        {
            Navigation.NavigateTo("/kunden");
            return Task.CompletedTask;
        });
    }

    /// <summary>Words the question: which customer, what stays, what goes and that it is final.</summary>
    /// <param name="k">The customer.</param>
    /// <param name="vorschau">What is attached to the customer.</param>
    /// <returns>The question as one text.</returns>
    private static string LoeschFrage(KundeDto k, KundeLoeschVorschauDto vorschau)
    {
        var saetze = new List<string>
        {
            $"„{k.Name}“ wirklich löschen?",
            "Anschrift, Ansprechpartner, Telefon und E-Mail werden gelöscht.",
        };
        var termine = vorschau.Durchgefuehrt + vorschau.Abgeschlossen + vorschau.Storniert;
        if (termine > 0)
            saetze.Add(termine == 1 ? "1 Termin behält den Namen als Text." : $"{termine} Termine behalten den Namen als Text.");
        if (vorschau.Rechnungen + vorschau.Spielauftraege > 0)
            saetze.Add($"Rechnungen ({vorschau.Rechnungen}) und Spielaufträge ({vorschau.Spielauftraege}) bleiben erhalten, "
                + "lassen sich aber nicht mehr neu erzeugen oder per Mail senden.");
        if (vorschau.Dateien > 0)
            saetze.Add(vorschau.Dateien == 1 ? "1 Datei wird mit gelöscht." : $"{vorschau.Dateien} Dateien werden mit gelöscht.");
        if (vorschau.PreisOhneRechnung > 0)
            saetze.Add((vorschau.PreisOhneRechnung == 1
                    ? "Achtung: 1 durchgeführter Termin mit Preis hat keine Rechnung."
                    : $"Achtung: {vorschau.PreisOhneRechnung} durchgeführte Termine mit Preis haben keine Rechnung.")
                + " Danach lässt sich keine mehr erzeugen.");
        saetze.Add("Das kann nicht rückgängig gemacht werden.");
        return string.Join(" ", saetze);
    }
}
