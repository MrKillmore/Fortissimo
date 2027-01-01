using Fortissimo.Shared.Termine;
using Fortissimo.Web.Api;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class TerminBesetzung
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;

    [Parameter] public int TerminId { get; set; }

    private TerminBesetzungDto? besetzung;
    private bool laeuft = true;
    private string? ladefehler;

    /// OnParametersSetAsync statt OnInitializedAsync - dieselbe Begruendung wie auf der
    /// Terminseite: Ein Wechsel des Routenparameters laesst die Komponente stehen.
    ///
    /// `laeuft` bleibt aus, wenn schon Zahlen dastehen: Ein erneutes Laden soll den Block
    /// nicht gegen "wird geladen …" tauschen und die Seite springen lassen.
    protected override async Task OnParametersSetAsync()
    {
        laeuft = besetzung is null;
        ladefehler = await Ladehelfer.Fehlermeldung(
            async () => besetzung = await Api.TerminBesetzung(TerminId),
            "Die Besetzung konnte nicht geladen werden.");
        laeuft = false;
    }

    /// Die Summenzeile der Tabelle.
    ///
    /// Gerechnet wird hier und nicht im Markup, damit die Zahlen einmal an einer Stelle
    /// stehen statt siebenmal als Ausdruck zwischen den Zellen.
    ///
    /// Bei der Mindestanzahl zaehlen nur die Zeilen mit, die eine hinterlegt haben: Eine Zeile
    /// ohne Vorgabe ist keine Vorgabe von Null. Haette man sie mitgezaehlt, behauptete die
    /// Summe eine Mindestbesetzung, die niemand festgelegt hat.
    private (int Zugesagt, int Abgesagt, int NichtBeantwortet, int Anwesend, int Mindestanzahl, int Moeglich) summen =>
        besetzung is null
            ? (0, 0, 0, 0, 0, 0)
            : (besetzung.Zeilen.Sum(z => z.Zugesagt),
               besetzung.Zeilen.Sum(z => z.Abgesagt),
               besetzung.Zeilen.Sum(z => z.NichtBeantwortet),
               besetzung.Zeilen.Sum(z => z.Anwesend),
               besetzung.Zeilen.Sum(z => z.Mindestanzahl ?? 0),
               besetzung.Zeilen.Sum(z => z.Moeglich));
}
