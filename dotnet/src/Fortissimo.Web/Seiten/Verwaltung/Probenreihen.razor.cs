using Fortissimo.Shared.Probenreihen;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Muster B wie /instrumententypen. Die Einzelproben einer Reihe stehen unter
/// /probenreihen/{id}; ein Zeilenklick oeffnet den Bearbeiten-Dialog, zu den Einzelproben
/// fuehren die Zeilenaktion "Einzelproben" und ein Knopf im Dialog.
public partial class Probenreihen
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// Alle drei Teile muessen da sein, sonst stuende "Dienstag –" in der Liste.
    private static string Rhythmus(ProbenreiheDto reihe) =>
        reihe.Wochentag is null || reihe.Startzeit is null || reihe.Endzeit is null
            ? "–"
            : $"{Anzeige.Wochentag(reihe.Wochentag)} {reihe.Startzeit}–{reihe.Endzeit}";

    /// Alle DTO-Felder ausser Id sind erreichbar; die vier selten gebrauchten stehen auf
    /// StandardVerborgen und lassen sich ueber die Spaltenauswahl einblenden.
    private static List<Spalte<ProbenreiheDto>> Spalten =>
    [
        new("Name", r => r.Wert),
        new("Rhythmus", Rhythmus, Sortwert: r => r.Wochentag),
        new("Probenort", r => r.Probenort ?? "–"),
        new("Status", r => r.Aktiv ? "Aktiv" : "Inaktiv"),
        new("Wochentag", r => Anzeige.Wochentag(r.Wochentag), StandardVerborgen: true, Sortwert: r => r.Wochentag),
        new("Startzeit", r => r.Startzeit ?? "–", StandardVerborgen: true),
        new("Endzeit", r => r.Endzeit ?? "–", StandardVerborgen: true),
        new("Sortierung", r => r.Sortierung.ToString(), StandardVerborgen: true, Sortwert: r => r.Sortierung),
    ];

    private List<ProbenreiheDto> reihen = [];
    private bool laeuft = true;
    private string? fehler;

    protected override Task OnInitializedAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => reihen = await Api.Probenreihen());
        laeuft = false;
    }

    private void Bearbeiten(ProbenreiheDto? reihe)
    {
        Navigation.NavigateTo(reihe is null ? "/probenreihen/neu" : $"/probenreihen/{reihe.Id}/bearbeiten");
    }
}
