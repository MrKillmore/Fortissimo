using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Pflege der einfachen Stammdaten-Werte (Anreden, Mitgliedsstatus, Groessen, ...).
/// Kategorien mit eigener Fachlichkeit (Instrumententypen, Terminarten, Probenreihen) haben
/// eigene Seiten.
public partial class Stammdaten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    /// Welche Kategorie beim Aufruf offen sein soll - so findet der Rueckweg von der
    /// Formularseite wieder dorthin zurueck, wo der Benutzer war. Ohne Angabe die erste.
    [SupplyParameterFromQuery(Name = "kategorie")] private string? KategorieAusAdresse { get; set; }

    private List<StammdatenKategorieDto> kategorien = [];
    private List<StammdatenWertDto> werte = [];
    private int panelIndex;
    private bool laeuft = true;
    private string? fehler;

    /// Der Index kann ausserhalb liegen, solange nichts geladen ist.
    private StammdatenKategorieDto? Kategorie =>
        panelIndex >= 0 && panelIndex < kategorien.Count ? kategorien[panelIndex] : null;

    /// Der Ausdruck traegt die Kategorie im Titel - ohne sie hiessen alle zwoelf Listen
    /// gleich. `null` heisst "nichts zu drucken"; dann rendert die Tabelle keinen Knopf.
    private string? DruckTitel => Kategorie is { } k ? $"Stammdaten – {k.Label}" : null;

    private static List<Spalte<StammdatenWertDto>> Spalten =>
    [
        new("Wert", w => w.Wert),
        new("Sortierung", w => w.Sortierung.ToString(), Sortwert: w => w.Sortierung),
        new("Status", w => w.Aktiv ? "Aktiv" : "Inaktiv"),
    ];

    protected override async Task OnInitializedAsync()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => kategorien = await Api.StammdatenKategorien());
        laeuft = false;
        if (fehler is not null || kategorien.Count == 0) return;

        if (KategorieAusAdresse is { } schluessel)
        {
            var index = kategorien.FindIndex(k => k.Key == schluessel);
            if (index >= 0) panelIndex = index;
        }

        await Laden();
    }

    private async Task Wechseln(int index)
    {
        panelIndex = index;
        await Laden();
    }

    /// Mit auchInaktive: Ein abgeschalteter Wert muss auf der Pflegeseite sichtbar bleiben,
    /// sonst liesse er sich nie wieder einschalten.
    private async Task Laden()
    {
        if (Kategorie is not { } kategorie) return;
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () => werte = await Api.Stammdaten(kategorie.Key, auchInaktive: true));
        laeuft = false;
    }

    /// Fuehrt auf die Formularseite - seit dem 2026-09-15 gibt es keinen Dialog mehr. Die
    /// Kategorie geht im Pfad mit, weil der Anlegepfad ueber ihren Schluessel laeuft
    /// (POST stammdaten/{key}) und der Rueckweg denselben Reiter wieder oeffnen soll.
    private void Bearbeiten(StammdatenWertDto? wert)
    {
        if (Kategorie is not { } kategorie) return;
        Navigation.NavigateTo(wert is null
            ? $"/stammdaten/{kategorie.Key}/neu"
            : $"/stammdaten/{kategorie.Key}/{wert.Id}/bearbeiten");
    }
}
