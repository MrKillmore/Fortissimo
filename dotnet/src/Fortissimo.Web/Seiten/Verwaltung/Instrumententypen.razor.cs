using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Muster B des Uebersichtsplans: die Tabelle fuellt die Seite, ein Zeilenklick oeffnet das
/// Formular als Dialog darueber, "Neu" oeffnet denselben Dialog leer. Vorgabe des Nutzers:
/// "Formulare oeffnen eigenstaendig, nie neben der Liste" - ohne Ausnahme.
public partial class Instrumententypen
{
    // Voll qualifiziert: "Api" ist zugleich Namensraum und Klasse - der bare Typname waere
    // im Namensraum Fortissimo.Web.Seiten.Verwaltung CS0118.
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;

    private List<InstrumententypDto> typen = [];
    private List<StammdatenWertDto> vortragsarten = [];
    /// Je Vortragsart eine eigene Torte. Frueher war es EINE Verteilung ueber alle
    /// Zuordnungen - und weil ein Mitglied je Vortragsart eine eigene Zuordnung hat,
    /// zeigte die Torte doppelt so viele "Mitglieder", wie der Verein hat.
    private List<(string Vortragsart, IReadOnlyList<Balken> Balken)> verteilungen = [];
    private bool laeuft = true;
    private string? fehler;

    /// Alle Felder des DTO ausser Id stehen als Spalte bereit (globale Vorgabe "bei neuen
    /// Listen alle DTO-Felder als Zusatzspalte anbieten"). Sortierung traegt einen
    /// Zahl-Sortwert: nach der Anzeige sortiert stuende "10" vor "9".
    ///
    /// Kein `static`: Vortragsarten() greift auf die geladenen Vortragsarten zu.
    private List<Spalte<InstrumententypDto>> Spalten =>
    [
        new("Name", t => t.Wert),
        new("Vortragsart", Vortragsarten),
        new("Status", t => t.Aktiv ? "Aktiv" : "Inaktiv"),
        new("Sortierung", t => t.Sortierung.ToString(), StandardVerborgen: true, Sortwert: t => t.Sortierung),
    ];

    /// Die Zuordnungstabelle traegt nur Fremdschluessel - den Namen liefert erst die
    /// Kategorie "vortragsarten" aus den Stammdaten. Eine unbekannte Id wird als "#7"
    /// gezeigt statt verschluckt: Sie waere sonst ein unsichtbarer Datenfehler.
    private string Vortragsarten(InstrumententypDto typ)
    {
        if (typ.Vortragsarten.Count == 0) return "–";
        return string.Join(", ", typ.Vortragsarten.Select(z =>
            vortragsarten.FirstOrDefault(v => v.Id == z.VortragsartId)?.Wert ?? $"#{z.VortragsartId}"));
    }

    protected override Task OnInitializedAsync() => Laden();

    /// Ueber Ladehelfer, nicht mit eigenem try/catch: Er faengt ApiFehler (Servermeldung)
    /// und breit Exception (Netzwerkfehler, Timeout, fehlgeschlagene Deserialisierung).
    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            typen = await Api.Instrumententypen();
            // Mit auchInaktive: Ein abgeschalteter Wert, der an einem bestehenden Typ haengt,
            // soll in der Spalte "Vortragsart" trotzdem mit Namen erscheinen.
            vortragsarten = await Api.Stammdaten("vortragsarten", auchInaktive: true);

            // Eine Nebenauskunft: Faellt sie aus, fehlt die Torte und die Pflegeliste steht
            // weiter. `Ladehelfer.NotfallsNichts` ist die Einzelwert-Fassung von `Notfalls`,
            // weil der Endpunkt kein List<T> liefert.
            var statistik = await Ladehelfer.NotfallsNichts(Api.StatistikMitglieder());
            verteilungen = statistik is null
                ? []
                : [.. statistik.InstrumenteJeVortragsart.Select(art =>
                    (art.Vortragsart, (IReadOnlyList<Balken>)Diagrammrechnung.Aus(art.Verteilung)))];
        });
        laeuft = false;
    }

    /// Fuehrt auf die Formularseite - seit dem 2026-09-15 gibt es keinen Dialog mehr
    /// ("ALLE Formulare sollen Einzelseiten sein"). `null` heisst anlegen.
    ///
    /// Die Vortragsarten holt die Zielseite selbst. Der Dialog bekam sie noch von hier
    /// gereicht, samt Filterung auf aktive plus die schon zugeordneten; eine Seite kann
    /// sich nichts reichen lassen.
    private void Bearbeiten(InstrumententypDto? typ) =>
        Navigation.NavigateTo(typ is null ? "/instrumententypen/neu" : $"/instrumententypen/{typ.Id}/bearbeiten");
}
