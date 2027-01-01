using Fortissimo.Shared.Termine;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// <summary>
/// Die Liste der vergangenen Termine, die noch nicht abgeschlossen sind, mit Sprung in die Terminbearbeitung.
/// </summary>
public partial class TerminPruefung
{
    private enum Ansicht { Alle, OhneAnwesenheit }

    private static readonly IReadOnlyList<Ansicht> Ansichten = Enum.GetValues<Ansicht>();

    // Voll qualifiziert: "Api" ist zugleich Namensraum und Klasse darin.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;

    private List<TerminPruefungDto> termine = [];
    private Ansicht ansicht = Ansicht.Alle;
    private HashSet<TerminPruefungDto> auswahl = [];
    private bool laeuft = true;
    private string? fehler;

    private static readonly IReadOnlyList<Spalte<TerminPruefungDto>> Spalten =
    [
        new("Datum", t => Anzeige.Tagesdatum(t.Datum), Sortwert: t => t.Datum),
        new("Termin", t => t.Bezeichnung),
        new("Status", t => Zusagedarstellung.Text(t.Status)),
        new("Offen", Gruende),
    ];

    private IReadOnlyList<TerminPruefungDto> Gefiltert => termine.Where(t => Passt(t, ansicht)).ToList();

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        fehler = await Ladehelfer.Fehlermeldung(async () => termine = await Api.TerminPruefung());
        laeuft = false;
    }

    /// <summary>Übernimmt die Auswahl der Tabelle – die Referenz, nicht deren Inhalt.</summary>
    private void AuswahlGeaendert(HashSet<TerminPruefungDto> gewaehlt) => auswahl = gewaehlt;

    /// <summary>Setzt die markierten Termine nach einer Rückfrage von Hand auf „abgeschlossen“.</summary>
    private Task Abschliessen()
    {
        var ids = auswahl.Select(t => t.Id).ToList();
        var satz = ids.Count == 1 ? "1 Termin" : $"{ids.Count} Termine";
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"Sollen {satz} auf „abgeschlossen“ gesetzt werden? Sie erscheinen dann nicht mehr in dieser Liste; den Status kann man jederzeit wieder ändern." },
            { x => x.Tun, () => Api.TermineAbschliessen(ids) },
            { x => x.ErfolgsMeldung, $"{satz} abgeschlossen." },
            { x => x.KnopfText, "Abschließen" },
            { x => x.Zerstoererisch, false },
        };
        return DialogService.ZeigenUndNeuLaden($"{satz} abschließen", parameter, NachAbschluss);
    }

    private async Task NachAbschluss()
    {
        auswahl = [];
        termine = await Api.TerminPruefung();
    }

    private static bool Passt(TerminPruefungDto t, Ansicht a) => a == Ansicht.Alle || t.OhneAnwesenheit;

    private int Anzahl(Ansicht a) => termine.Count(t => Passt(t, a));

    private void Umschalten(Ansicht neu) => ansicht = neu;

    /// <summary>Fasst zusammen, was an einem Termin noch offen ist, in einem Satzteil je Grund.</summary>
    private static string Gruende(TerminPruefungDto t)
    {
        var gruende = new List<string>();
        if (t.StatusOffen) gruende.Add("Status nicht „durchgeführt“");
        if (t.OhneAnwesenheit) gruende.Add("keine Anwesenheiten");
        if (t.RechnungFehlt) gruende.Add("Rechnung fehlt");
        if (t.RechnungOffen) gruende.Add("Rechnung offen");
        return string.Join(", ", gruende);
    }

    private static int KennungVon(TerminPruefungDto t) => t.Id;

    private void Oeffnen(TerminPruefungDto t) => Navigation.NavigateTo($"/termine/{t.Id}/bearbeiten");
}
