using Fortissimo.Shared.Erziehungsberechtigungen;
using Fortissimo.Shared.Mitglieder;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class Erziehungsberechtigte
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    [Parameter, EditorRequired] public int KindId { get; set; }

    private List<ErziehungsberechtigungDto> verknuepfungen = [];
    private List<MitgliedDto> mitglieder = [];
    private int? gewaehlteId;
    private bool laeuft = true;
    private string? fehler;
    private string? fehlerNeu;

    /// Alle ausser dem Kind selbst und den bereits Verknuepften. Die Mitgliedsnummer steht
    /// in Klammern dahinter - bei zwei gleichnamigen Personen ist sie das Einzige, was sie
    /// unterscheidet.
    private IReadOnlyList<Auswahleintrag> Waehlbare =>
    [
        .. mitglieder
            .Where(m => m.Id != KindId && verknuepfungen.All(v => v.ErziehungsberechtigterId != m.Id))
            .Select(m => new Auswahleintrag(m.Id,
                $"{m.Nachname}, {m.Vorname}" + (m.Mitgliedsnummer is { } nr ? $" ({nr})" : ""))),
    ];

    protected override Task OnParametersSetAsync() => Laden();

    private async Task Laden()
    {
        laeuft = true;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
        {
            verknuepfungen = await Api.Erziehungsberechtigte(KindId);
            mitglieder = await Api.Mitglieder();
        });
        laeuft = false;
    }

    private async Task Hinzufuegen()
    {
        fehlerNeu = null;
        if (gewaehlteId is null) return;
        try
        {
            await Api.ErziehungsberechtigungAnlegen(KindId,
                new CreateErziehungsberechtigungDto { ErziehungsberechtigterId = gewaehlteId });
            gewaehlteId = null;
            Rueckmeldung.Erfolg("Erziehungsberechtigter verknüpft.");
            await Laden();
        }
        catch (ApiFehler e)
        {
            fehlerNeu = e.Message;
        }
        // Breiter als `catch (ApiFehler)`: Ein Verbindungsabbruch ist eine
        // HttpRequestException, kein ApiFehler, und liefe aus dem Submit-Handler in Blazors
        // Sammelbehandlung - es gibt kein ErrorBoundary im Projekt, der Benutzer saehe das
        // blazor-error-ui-Band ("Reload"). Der Fehlertext ist in beiden Faellen derselbe,
        // weil es auch nur eine Handlungsanweisung gibt.
        catch (Exception)
        {
            fehlerNeu = "Das hat nicht geklappt. Bitte später noch einmal versuchen.";
        }
    }

    private Task Entfernen(ErziehungsberechtigungDto v)
    {
        var name = $"{v.Erziehungsberechtigter.Nachname}, {v.Erziehungsberechtigter.Vorname}";
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"Soll die Verknüpfung zu „{name}“ wirklich entfernt werden?" },
            { x => x.Tun, () => Api.ErziehungsberechtigungLoeschen(v.Id) },
            { x => x.ErfolgsMeldung, "Erziehungsberechtigter entfernt." },
        };
        return DialogService.ZeigenUndNeuLaden("Erziehungsberechtigten entfernen", parameter, Laden);
    }
}
