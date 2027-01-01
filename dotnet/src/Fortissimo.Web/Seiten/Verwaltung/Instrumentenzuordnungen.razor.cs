using Fortissimo.Shared.Instrumententypen;
using Fortissimo.Shared.Instrumentenzuordnungen;
using Fortissimo.Shared.Stammdaten;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Instrumentenzuordnungen
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    [Parameter, EditorRequired] public int MitgliedId { get; set; }

    private List<InstrumentenzuordnungDto> zuordnungen = [];
    private List<InstrumententypDto> typen = [];
    private List<StammdatenWertDto> vortragsarten = [];
    private int? vortragsartId;
    private int? instrumententypId;
    private int stimme = 1;
    private bool laeuft = true;
    private string? fehler;
    private string? fehlerNeu;

    /// Ein Mitglied spielt je Vortragsart genau ein Instrument - eine belegte Vortragsart
    /// wird nicht noch einmal angeboten.
    ///
    /// `v.Aktiv` steht hier, weil `Laden()` die Vortragsarten mit `auchInaktive: true` holt
    /// (fuer `Beschreibung`, siehe dort) - ohne diese Bedingung stuende eine abgeschaltete
    /// Vortragsart neu zur Auswahl. Dieselbe Regel wie in `Auswahleintrag.Aus`: neu
    /// zuordnen laesst sich nur ein aktiver Wert.
    private IReadOnlyList<Auswahleintrag> FreieVortragsarten =>
    [
        .. vortragsarten
            .Where(v => v.Aktiv && zuordnungen.All(z => z.VortragsartId != v.Id))
            .Select(v => new Auswahleintrag(v.Id, v.Wert, v.Sortierung)),
    ];

    /// Nur aktive Typen, und davon nur die, die fuer die gewaehlte Vortragsart taugen.
    /// Ohne gewaehlte Vortragsart alle aktiven - so sieht man schon vorher, was es gibt.
    private IReadOnlyList<Auswahleintrag> PassendeTypen =>
    [
        .. typen
            .Where(t => t.Aktiv && (vortragsartId is not { } v || t.Vortragsarten.Any(x => x.VortragsartId == v)))
            .Select(t => new Auswahleintrag(t.Id, t.Wert, t.Sortierung)),
    ];

    private string Beschreibung(InstrumentenzuordnungDto z)
    {
        var art = vortragsarten.FirstOrDefault(v => v.Id == z.VortragsartId)?.Wert ?? $"#{z.VortragsartId}";
        var typ = typen.FirstOrDefault(t => t.Id == z.InstrumententypId)?.Wert ?? $"#{z.InstrumententypId}";
        return $"{art}: {typ} · {z.Stimme}. Stimme";
    }

    /// Wechselt die Vortragsart, passt der bisher gewaehlte Typ womoeglich nicht mehr -
    /// deshalb zuruecksetzen statt stillschweigend stehen lassen.
    private void VortragsartGewaehlt(int? id)
    {
        vortragsartId = id;
        instrumententypId = null;
    }

    protected override Task OnParametersSetAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            // NEBENLAEUFIG, nicht nacheinander: Keine der drei Abfragen haengt von einer
            // anderen ab. Sequenziell kostete das Oeffnen drei Umlaeufe hintereinander, und
            // zwar bei JEDER Mitgliederseite - die Zuordnungen stehen im ersten Reiter,
            // werden also immer geladen.
            var zuordnungenAufgabe = Api.Instrumentenzuordnungen(MitgliedId);
            var typenAufgabe = Api.Instrumententypen();
            // auchInaktive: true, weil `Beschreibung` den Namen einer bestehenden Zuordnung
            // in genau dieser Liste nachschlaegt - eine nachtraeglich abgeschaltete
            // Vortragsart stuende sonst als "#53" in der Zeile. Zur Auswahl angeboten
            // werden trotzdem nur aktive (siehe FreieVortragsarten).
            var vortragsartenAufgabe = Api.Stammdaten("vortragsarten", auchInaktive: true);

            await Task.WhenAll(zuordnungenAufgabe, typenAufgabe, vortragsartenAufgabe);

            zuordnungen = await zuordnungenAufgabe;
            typen = await typenAufgabe;
            vortragsarten = await vortragsartenAufgabe;
        });
        laeuft = false;
    }

    private async Task Hinzufuegen()
    {
        fehlerNeu = null;
        if (vortragsartId is null || instrumententypId is null) return;

        try
        {
            await Api.InstrumentenzuordnungAnlegen(MitgliedId, new CreateInstrumentenzuordnungDto
            {
                VortragsartId = vortragsartId,
                InstrumententypId = instrumententypId,
                Stimme = stimme,
            });
            vortragsartId = null;
            instrumententypId = null;
            stimme = 1;
            // Auch das Anlegen meldet, nicht nur das Entfernen.
            Rueckmeldung.Erfolg("Instrumentenzuordnung angelegt.");
            await Laden();
        }
        catch (ApiFehler e)
        {
            fehlerNeu = e.Message;
        }
        // Breiter gefangen als nur ApiFehler: Ein Verbindungsabbruch ist eine
        // HttpRequestException und liefe aus dem Submit-Handler in Blazors
        // Sammelbehandlung - es gibt kein ErrorBoundary im Projekt, der Benutzer saehe das
        // blazor-error-ui-Band ("Reload").
        catch (Exception)
        {
            fehlerNeu = "Das hat nicht geklappt. Bitte später noch einmal versuchen.";
        }
    }

    private Task Entfernen(InstrumentenzuordnungDto z)
    {
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"Soll die Zuordnung „{Beschreibung(z)}“ wirklich entfernt werden?" },
            { x => x.Tun, () => Api.InstrumentenzuordnungLoeschen(z.Id) },
            { x => x.ErfolgsMeldung, "Instrumentenzuordnung entfernt." },
        };
        return DialogService.ZeigenUndNeuLaden("Instrumentenzuordnung entfernen", parameter, Laden);
    }
}
