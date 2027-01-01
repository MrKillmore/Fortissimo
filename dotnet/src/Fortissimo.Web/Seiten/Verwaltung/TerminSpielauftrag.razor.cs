using Fortissimo.Shared;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Spielauftraege;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

/// Wortgleich zu TerminRechnung.razor.cs, mit vier Unterschieden: die Spielauftrags-
/// Endpunkte statt der Rechnungs-Endpunkte, `Vorgangsdarstellung.AlleSpielauftrag`,
/// `Kundenpostart.Spielauftrag` - und es gibt weder Zahlungsart noch Betragszeile.
/// Warum die beiden getrennt bleiben, steht in TerminSpielauftrag.razor.
public partial class TerminSpielauftrag
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    /// Voll qualifiziert: Der Dateibrowser heisst `Fortissimo.Web.Seiten.Verwaltung.Dateien`
    /// und liegt damit im EIGENEN Namensraum dieser Datei - der gewinnt vor dem
    /// `using Fortissimo.Web.Bausteine`, und `Dateien` loeste hier sonst auf die SEITE auf
    /// (CS1061: kein `Speichere`). Auch der FELDname ist ein anderer: Hiesse er weiter
    /// `Dateien`, meinte ein Bezeichner in dieser Datei je nach Kontext zwei verschiedene
    /// Dinge. Auf dem Dateibrowser heisst er ohnehin `Dateidienst`, erzwungen durch CS0542.
    [Inject] private Fortissimo.Web.Bausteine.Dateien Dateidienst { get; set; } = null!;

    [Parameter, EditorRequired] public int TerminId { get; set; }

    /// <summary>Gets or sets a value indicating whether the appointment has no customer, so nothing can be created again.</summary>
    [Parameter] public bool OhneKunde { get; set; }

    /// <summary>Gets the sentence of the delete question about creating the document again.</summary>
    private string Neuanlage => OhneKunde
        ? "Diesem Termin ist kein Kunde zugeordnet, danach lässt sich kein neuer Spielauftrag erzeugen."
        : "Danach lässt sich ein neuer erzeugen.";

    private SpielauftragMitTerminDto? spielauftrag;
    private DateianhangDto? anhang;

    /// Siehe TerminRechnung.
    private bool anhangFehlt;
    private bool laeuft = true;
    private bool laeuftAktion;
    /// Nur fuer die Aufschrift "Wird geladen…" am Kundenpost-Knopf - `laeuftAktion` sperrt
    /// alle Knoepfe, dieses Feld sagt, WELCHER gerade laeuft.
    private string? fehler;

    private static IReadOnlyList<Auswahleintrag> Statuswerte =>
        [.. Vorgangsdarstellung.AlleSpielauftrag.Select(s => new Auswahleintrag((int)s, Vorgangsdarstellung.Text(s)))];

    protected override Task OnParametersSetAsync() => Laden();

    /// Der Anhangabruf liegt AUSSERHALB von `Fehlermeldung` - siehe die ausfuehrliche
    /// Begruendung an TerminRechnung.Laden.
    private async Task Laden()
    {
        laeuft = true;
        anhang = null;
        anhangFehlt = false;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
            spielauftrag = (await Api.Spielauftraege()).FirstOrDefault(s => s.TerminId == TerminId));

        // Das PDF liegt in der Kundenakte - siehe TerminRechnung.
        if (fehler is null && spielauftrag?.DateianhangId is { } id)
        {
            try { anhang = await Api.Dateianhang(id); }
            catch (Exception) { anhangFehlt = true; }
        }
        laeuft = false;
    }

    private async Task Erzeugen()
    {
        laeuftAktion = true;
        try
        {
            await Api.SpielauftragErzeugen(TerminId);
            Rueckmeldung.Erfolg("Spielauftrag erzeugt.");
            await Laden();
        }
        // Die Klartextmeldung des Servers durchreichen, nicht ersetzen: "Termin hat keinen
        // Kunden zugeordnet", "Für diesen Termin existiert bereits ein Spielauftrag" -
        // jede davon nennt, was zu tun ist.
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Der Spielauftrag konnte nicht erzeugt werden.");
        }
        finally
        {
            laeuftAktion = false;
        }
    }

    /// `UpdateSpielauftragDto` ist kein `Feld<T>`-DTO - der Status ist bei jedem Aufruf
    /// Pflicht, deshalb nimmt `Api.SpielauftragStatusSetzen` ihn schlicht als Wert.
    private async Task StatusGewaehlt(int? wert)
    {
        if (wert is not { } zahl || spielauftrag is not { } s) return;
        if ((SpielauftragStatus)zahl == s.Status) return;
        try
        {
            await Api.SpielauftragStatusSetzen(s.Id, (SpielauftragStatus)zahl);
            await Laden();
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Der Status konnte nicht gespeichert werden.");
        }
    }


    /// Loescht den Vorgang samt PDF und laedt danach neu - der Abschnitt zeigt dann wieder
    /// den Erzeugen-Knopf.
    ///
    /// Die Rueckfrage nennt den STATUS: Einen frisch erzeugten Entwurf zu loeschen ist
    /// etwas anderes, als einen unterschriebenen Auftrag zu entfernen. Gesperrt wird trotzdem
    /// nichts - der Nutzer hat das am 2026-09-17 entschieden, und die Vorgangsnummer
    /// laesst sich dabei nicht manipulieren.
    private Task Loeschen()
    {
        if (spielauftrag is not { } vorgang) return Task.CompletedTask;

        var parameter = new MudBlazor.DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"Der Spielauftrag ({Vorgangsdarstellung.Text(vorgang.Status)}) wird mit dem PDF gelöscht. {Neuanlage} Das kann nicht rückgängig gemacht werden." },
            { x => x.Tun, () => Api.SpielauftragLoeschen(vorgang.Id) },
            { x => x.ErfolgsMeldung, "Spielauftrag gelöscht." },
        };
        return DialogService.ZeigenUndNeuLaden("Spielauftrag löschen", parameter, Laden);
    }

    private Task Herunterladen(DateianhangDto a) => Dateidienst.Herunterladen(Api, Rueckmeldung, a);

    /// Der Entwurf wird VOR dem Oeffnen geladen - schlaegt das fehl, geht kein Dialog auf
    /// und die Servermeldung steht als Snackbar da (siehe den Kommentar an
    /// Bausteine/KundenpostDialog).
    /// Fuehrt auf die Kundenpost-Seite - seit dem 2026-09-15 gibt es keinen Dialog mehr.
    /// Den Entwurf laedt die Zielseite selbst; hier wird nur noch gesprungen.
    private void AnKundenSenden()
    {
        if (spielauftrag is not { } v) return;
        Navigation.NavigateTo($"/termine/{TerminId}/kundenpost/spielauftrag/{v.Id}");
    }
}
