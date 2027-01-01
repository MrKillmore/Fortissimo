using Fortissimo.Shared;
using Fortissimo.Shared.Einzelproben;
using Fortissimo.Shared.Probenreihen;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Einzelproben
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    [Parameter] public int Id { get; set; }

    private ProbenreiheDto? reihe;
    private List<EinzelprobeDto> proben = [];
    private DateTime? neuesDatum;
    private bool laeuft = true;
    private bool legtAn;
    private bool reiheFehlt;
    private string? fehler;

    /// Ein Ladefehler NACH dem ersten erfolgreichen Laden - er steht neben der Liste, nicht
    /// an ihrer Stelle. `Ladezustand` rendert seinen Fehlerzweig STATT des Inhalts, ein
    /// `fehler` an dieser Stelle loeschte also die Liste, die Suche und die Spaltenauswahl
    /// des Benutzers, weil das Neuladen nach einem Anlegen einmal danebenging. Gegenstueck
    /// zu `taktfehler` in `NachrichtDetail`.
    private string? nachladefehler;

    private bool schonGeladen;
    private int zuletztGeladen;

    private string Titel => reihe is { } r ? $"Einzelproben – {r.Wert}" : "Einzelproben";

    private static string StatusText(EinzelprobeDto p) =>
        p.Status == EinzelprobeStatus.AUSGEFALLEN ? "Fällt aus" : "Findet statt";

    /// Alle DTO-Felder sind erreichbar; drei stehen sichtbar, der Rest ueber die
    /// Spaltenauswahl (Vollstaendigkeitsregel des Uebersichtsplans).
    private static List<Spalte<EinzelprobeDto>> Spalten =>
    [
        // `Sortwert` auf das DateTime: Als Zeichenkette stuende "01.12.2026" vor
        // "31.01.2026".
        new("Datum", p => Anzeige.Tagesdatum(p.Datum), Sortwert: p => p.Datum),
        new("Status", StatusText),
        new("Abweichender Ort", p => p.AbweichenderProbenort ?? "–"),
        new("Sonderausrüstung", p => p.SonderausruestungsHinweis ?? "–", StandardVerborgen: true),
        new("Probenplan", p => p.Probenplan ?? "–", StandardVerborgen: true),
        new("Id", p => p.Id.ToString(), StandardVerborgen: true, Sortwert: p => p.Id),
        new("Angelegt", p => Anzeige.Zeitpunkt(p.CreatedAt), StandardVerborgen: true,
            Sortwert: p => p.CreatedAt),
    ];

    protected override async Task OnParametersSetAsync()
    {
        if (Id == zuletztGeladen) return;
        zuletztGeladen = Id;
        await Laden();
    }

    /// Die Reihe UND ihre Proben in einem Block: Beide gehoeren zur Hauptauskunft dieser
    /// Seite. Kein `Notfalls` - ohne die Reihe stuende kein Titel da, ohne die Proben keine
    /// Liste, und beides gehoert gemeldet.
    private async Task Laden()
    {
        // Beim NACHladen bleibt die Liste stehen: Ein Fortschrittsbalken an ihrer Stelle
        // waere genauso ein Verlust wie der Fehlerzweig (siehe `nachladefehler`).
        laeuft = !schonGeladen;
        reiheFehlt = false;
        var meldung = await Ladehelfer.Fehlermeldung(async () =>
        {
            reihe = (await Api.Probenreihen()).FirstOrDefault(r => r.Id == Id);
            if (reihe is null) { reiheFehlt = true; return; }
            proben = await Api.Einzelproben(Id);
            schonGeladen = true;
        });
        fehler = schonGeladen ? null : meldung;
        nachladefehler = schonGeladen ? meldung : null;
        laeuft = false;
    }

    private async Task Anlegen()
    {
        if (neuesDatum is not { } tag) return;
        legtAn = true;
        try
        {
            // `Kalendertag.AusEingabe` macht aus dem lokalen Datum des Pickers eine
            // UTC-Mitternacht - dieselbe Umrechnung wie beim Termindatum. Ohne sie laege
            // eine Probe unter Europe/Berlin einen Tag frueher in der Datenbank.
            await Api.EinzelprobeAnlegen(Id, Kalendertag.AusEingabe(tag)!.Value);
            neuesDatum = null;
            Rueckmeldung.Erfolg("Einzelprobe angelegt.");
            await Laden();
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Die Einzelprobe konnte nicht angelegt werden.");
        }
        finally
        {
            legtAn = false;
        }
    }

    /// Fuehrt auf die Formularseite - seit dem 2026-09-15 gibt es keinen Dialog mehr.
    private void Bearbeiten(EinzelprobeDto probe) =>
        Navigation.NavigateTo($"/einzelproben/{probe.Id}/bearbeiten");

    private Task Loeschen(EinzelprobeDto probe)
    {
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            {
                x => x.Frage,
                $"Soll die Einzelprobe am {Anzeige.Tagesdatum(probe.Datum)} wirklich gelöscht werden? "
                + "Das kann nicht rückgängig gemacht werden."
            },
            { x => x.Tun, () => Api.EinzelprobeLoeschen(probe.Id) },
            { x => x.ErfolgsMeldung, "Einzelprobe gelöscht." },
        };
        return DialogService.ZeigenUndNeuLaden(
            $"Einzelprobe am {Anzeige.Tagesdatum(probe.Datum)} löschen", parameter, Laden);
    }
}
