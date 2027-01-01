using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Shared.Terminarten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Muster B des Uebersichtsplans, wie Instrumententypen und Probenreihen - die erste Seite
/// mit einer Unterliste im Formular (Mindestbesetzung), deshalb auch der erste Nutzer von
/// Bausteine/Auswahlfeld (siehe TerminartDialog).
public partial class Terminarten
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private List<TerminartDto> arten = [];
    private List<InstrumententypDto> instrumententypen = [];
    private List<StammdatenWertDto> vortragsarten = [];
    private bool laeuft = true;
    private string? fehler;

    /// Alle DTO-Felder ausser Id sind erreichbar. Der Preis traegt einen Zahl-Sortwert, weil
    /// "250,00 €" als Zeichenkette vor "60,00 €" stuende.
    ///
    /// Die Spalten sind hier KEIN `static`-Ausdruck mehr: Die Vortragsart steht im DTO als
    /// Id und braucht die geladene Stammdatenliste, um einen Namen zu ergeben.
    private List<Spalte<TerminartDto>> Spalten =>
    [
        new("Name", a => a.Wert),
        // Sichtbar statt versteckt: Ohne Vortragsart kann die Besetzungsuebersicht eines
        // Termins nicht rechnen - welche Terminart noch keine hat, gehoert auf einen Blick
        // erkennbar.
        new("Vortragsart", VortragsartText, Sortwert: VortragsartText),
        new("Preisvorschlag", a => Anzeige.EuroOderStrich(a.PreisvorschlagCent),
            Sortwert: a => a.PreisvorschlagCent),
        new("Status", a => a.Aktiv ? "Aktiv" : "Inaktiv"),
        new("Mindestbesetzung", a => a.Mindestbesetzung.Count == 0 ? "–" : $"{a.Mindestbesetzung.Count} Zeilen",
            StandardVerborgen: true, Sortwert: a => a.Mindestbesetzung.Count),
        new("Statistik", a => a.FuerStatistik ? "Ja" : "Nein", StandardVerborgen: true),
        new("Sortierung", a => a.Sortierung.ToString(), StandardVerborgen: true, Sortwert: a => a.Sortierung),
    ];

    /// Die Vortragsart als Klartext. Ohne Zuordnung ein Gedankenstrich wie ueberall sonst,
    /// eine unbekannte Id als "#7" - die Liste soll nicht wegen eines geloeschten
    /// Stammdatenwerts leer bleiben.
    private string VortragsartText(TerminartDto art) =>
        art.VortragsartId is not { } id
            ? "–"
            : vortragsarten.FirstOrDefault(v => v.Id == id)?.Wert ?? $"#{id}";

    protected override Task OnInitializedAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            arten = await Api.Terminarten();
            instrumententypen = await Api.Instrumententypen();
            // Nur zum Aufloesen des Namens - faellt sie aus, steht "#7" statt "Marsch" und
            // die Liste bleibt brauchbar (Ladehelfer.Notfalls).
            vortragsarten = await Ladehelfer.Notfalls(Api.Stammdaten("vortragsarten", auchInaktive: true));
        });
        laeuft = false;
    }

    /// Fuehrt auf die Formularseite - seit dem 2026-09-15 gibt es keinen Dialog mehr.
    private void Bearbeiten(TerminartDto? art) =>
        Navigation.NavigateTo(art is null ? "/terminarten/neu" : $"/terminarten/{art.Id}/bearbeiten");
}
