using Fortissimo.Shared.Ausruestungsgegenstaende;
using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Route ist /ausruestungsgegenstaende, die Klasse heisst nach der Beschriftung der
/// Seitenleiste ("Ausrüstung").
public partial class Ausruestung
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private List<AusruestungsgegenstandDto> stuecke = [];
    private List<StammdatenWertDto> typen = [];
    private List<InstrumententypDto> instrumententypen = [];
    private List<MitgliedDto> mitglieder = [];
    private bool laeuft = true;
    private string? fehler;

    /// Der Status steht nirgends in der Datenbank - er ergibt sich. Die Reihenfolge ist
    /// fachlich: Ein ausgemustertes Stueck, das noch bei jemandem liegt, ist ausgemustert.
    public static string StatusText(AusruestungsgegenstandDto stueck) =>
        stueck.Ausgemustert ? "Ausgemustert"
        : stueck.AusgegebenAnMitgliedId is not null ? "Ausgegeben"
        : "Im Lager";

    private string TypText(AusruestungsgegenstandDto s) =>
        typen.FirstOrDefault(t => t.Id == s.AusruestungstypId)?.Wert ?? $"#{s.AusruestungstypId}";

    private string InstrumententypText(AusruestungsgegenstandDto s) =>
        s.InstrumententypId is not { } id ? "–"
        : instrumententypen.FirstOrDefault(t => t.Id == id)?.Wert ?? $"#{id}";

    private string MitgliedText(AusruestungsgegenstandDto s)
    {
        if (s.AusgegebenAnMitgliedId is not { } id) return "–";
        var mitglied = mitglieder.FirstOrDefault(m => m.Id == id);
        return mitglied is null ? $"#{id}" : $"{mitglied.Vorname} {mitglied.Nachname}";
    }

    /// Kalenderdatum, kein Zeitpunkt: Anzeige.Tagesdatum rechnet nicht um (das Datum steht
    /// als UTC-Mitternacht in der Datenbank). Der Sortwert ist der DateTime selbst - damit
    /// sortiert die Spalte nach dem Tag und nicht nach "01." vor "31.".
    private static string DatumText(DateTime? datum) => datum is null ? "–" : Anzeige.Tagesdatum(datum.Value);

    private List<Spalte<AusruestungsgegenstandDto>> Spalten =>
    [
        new("Typ", TypText),
        new("Inventarnummer", s => s.Inventarnummer ?? "–"),
        new("Ausgegeben an", MitgliedText),
        new("Status", StatusText),
        new("Instrumententyp", InstrumententypText, StandardVerborgen: true),
        new("Ausprägung", s => s.Auspraegung ?? "–", StandardVerborgen: true),
        new("Anschaffungsdatum", s => DatumText(s.Anschaffungsdatum), StandardVerborgen: true,
            Sortwert: s => s.Anschaffungsdatum),
        new("Anschaffungspreis", s => Anzeige.EuroOderStrich(s.AnschaffungspreisCent), StandardVerborgen: true,
            Sortwert: s => s.AnschaffungspreisCent),
        new("Ausgegeben am", s => DatumText(s.Ausgabedatum), StandardVerborgen: true,
            Sortwert: s => s.Ausgabedatum),
        new("Ausgemustert", s => s.Ausgemustert ? "Ja" : "Nein", StandardVerborgen: true),
        new("Angelegt", s => Anzeige.Zeitpunkt(s.CreatedAt), StandardVerborgen: true,
            Sortwert: s => s.CreatedAt),
    ];

    protected override Task OnInitializedAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            stuecke = await Api.Ausruestungsgegenstaende();
            typen = await Api.Stammdaten("ausruestungstypen", auchInaktive: true);
            instrumententypen = await Api.Instrumententypen();
            mitglieder = await Api.Mitglieder();
        });
        laeuft = false;
    }

    /// Fuehrt auf die Formularseite - seit dem 2026-09-15 gibt es keinen Dialog mehr.
    private void Bearbeiten(AusruestungsgegenstandDto? stueck) =>
        Navigation.NavigateTo(stueck is null
            ? "/ausruestungsgegenstaende/neu"
            : $"/ausruestungsgegenstaende/{stueck.Id}/bearbeiten");
}
