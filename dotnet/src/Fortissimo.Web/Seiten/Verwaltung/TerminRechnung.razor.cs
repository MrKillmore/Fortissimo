using Fortissimo.Shared;
using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Shared.Json;
using Fortissimo.Shared.Rechnungen;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class TerminRechnung
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private IDialogService DialogService { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    /// Voll qualifiziert: Der Dateibrowser heisst `Fortissimo.Web.Seiten.Verwaltung.Dateien`
    /// und liegt damit im EIGENEN Namensraum dieser Datei - der gewinnt vor dem
    /// `using Fortissimo.Web.Bausteine`, und `Dateien` loeste hier sonst auf die SEITE auf
    /// (CS1061: kein `Speichere`). Auch der FELDname ist ein anderer: Hiesse er weiter
    /// `Dateien`, staende in dieser Datei ein Bezeichner, der je nach Kontext zwei
    /// verschiedene Dinge meint.
    [Inject] private Fortissimo.Web.Bausteine.Dateien Dateidienst { get; set; } = null!;

    [Parameter, EditorRequired] public int TerminId { get; set; }

    /// <summary>Gets or sets a value indicating whether the appointment has no customer, so nothing can be created again.</summary>
    [Parameter] public bool OhneKunde { get; set; }

    /// <summary>Gets the sentence of the delete question about creating the document again.</summary>
    private string Neuanlage => OhneKunde
        ? "Diesem Termin ist kein Kunde zugeordnet, danach lässt sich keine neue Rechnung erzeugen."
        : "Danach lässt sich eine neue Rechnung erzeugen.";

    private RechnungMitTerminDto? rechnung;
    private DateianhangDto? anhang;

    /// Die Rechnung steht, ihr PDF nicht - siehe `Laden`. Getrennt von `anhang is null`,
    /// weil das auch "diese Rechnung hat gar kein PDF" heisst und dann kein Hinweis gehoert.
    private bool anhangFehlt;
    private bool laeuft = true;
    private bool laeuftAktion;
    /// Nur fuer die Aufschrift "Wird geladen…" am Kundenpost-Knopf - `laeuftAktion` sperrt
    /// alle Knoepfe, dieses Feld sagt, WELCHER gerade laeuft.
    private string? fehler;

    private static IReadOnlyList<Auswahleintrag> Statuswerte =>
        [.. Vorgangsdarstellung.AlleRechnung.Select(s => new Auswahleintrag((int)s, Vorgangsdarstellung.Text(s)))];

    private static IReadOnlyList<Auswahleintrag> Zahlungsarten =>
        [.. Vorgangsdarstellung.AlleZahlungsarten.Select(z => new Auswahleintrag((int)z, Vorgangsdarstellung.Text(z)))];

    protected override Task OnParametersSetAsync() => Laden();

    /// **Der Anhangabruf liegt AUSSERHALB von `Fehlermeldung`.** Stand er darin, ersetzte
    /// ein fehlgeschlagener Einzelabruf den ganzen Abschnitt durch eine nackte Fehlermeldung:
    /// kein Statusfeld, keine Zahlungsart, keine Betragszeile - die Rechnung liess sich nicht
    /// mehr auf "Bezahlt" setzen, obwohl mit ihr selbst alles in Ordnung war. Der Ausloeser
    /// ist alltaeglich: Das PDF liegt in der KUNDENakte, und deren Dateien-Reiter bietet das
    /// Loeschen an - danach zeigt `rechnung.DateianhangId` ins Leere. Statt des
    /// Download-Knopfs steht dann ein kurzer Hinweis - stumm verschwinden soll er nicht.
    private async Task Laden()
    {
        laeuft = true;
        anhang = null;
        anhangFehlt = false;
        fehler = await Ladehelfer.Fehlermeldung(async () =>
            rechnung = (await Api.Rechnungen()).FirstOrDefault(r => r.TerminId == TerminId));

        // Das PDF liegt in der Kundenakte; die Rechnung merkt sich, welches davon ihres ist -
        // suchen liesse es sich dort nicht mehr.
        if (fehler is null && rechnung?.DateianhangId is { } id)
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
            await Api.RechnungErzeugen(TerminId);
            Rueckmeldung.Erfolg("Rechnung erzeugt.");
            await Laden();
        }
        // Die Klartextmeldung des Servers durchreichen, nicht ersetzen: "Termin hat keinen
        // Preis", "Termin hat keinen Kunden zugeordnet", "Für diesen Termin existiert
        // bereits eine Rechnung" - jede davon nennt, was zu tun ist.
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler("Die Rechnung konnte nicht erzeugt werden.");
        }
        finally
        {
            laeuftAktion = false;
        }
    }

    private Task StatusGewaehlt(int? wert) =>
        wert is { } zahl && rechnung is { } r && (RechnungStatus)zahl != r.Status
            ? Aendern(new UpdateRechnungDto { Status = Feld<RechnungStatus?>.Mit((RechnungStatus)zahl) },
                "Der Status konnte nicht gespeichert werden.")
            : Task.CompletedTask;

    /// **Ein geleertes Feld loescht die Zahlungsart NICHT.** `UpdateRechnungDto.Zahlungsart`
    /// ist zwar nullbar, aber ein versehentlich geloeschter Wert waere eine stille
    /// Aenderung an einem Buchungsbeleg.
    private Task ZahlungsartGewaehlt(int? wert) =>
        wert is { } zahl && rechnung is { } r && (Zahlungsart)zahl != r.Zahlungsart
            ? Aendern(new UpdateRechnungDto { Zahlungsart = Feld<Zahlungsart?>.Mit((Zahlungsart)zahl) },
                "Die Zahlungsart konnte nicht gespeichert werden.")
            : Task.CompletedTask;

    private async Task Aendern(UpdateRechnungDto dto, string fehlertext)
    {
        if (rechnung is not { } r) return;
        try
        {
            await Api.RechnungAendern(r.Id, dto);
            await Laden();
        }
        catch (ApiFehler e)
        {
            Rueckmeldung.Fehler(e.Message);
        }
        catch (Exception)
        {
            Rueckmeldung.Fehler(fehlertext);
        }
    }


    /// Loescht den Vorgang samt PDF und laedt danach neu - der Abschnitt zeigt dann wieder
    /// den Erzeugen-Knopf.
    ///
    /// Die Rueckfrage nennt den STATUS: Einen frisch erzeugten Entwurf zu loeschen ist
    /// etwas anderes, als eine bereits versendete Rechnung zurueckzunehmen. Gesperrt wird trotzdem
    /// nichts - der Nutzer hat das am 2026-09-17 entschieden, und die Rechnungsnummer
    /// laesst sich dabei nicht manipulieren.
    private Task Loeschen()
    {
        if (rechnung is not { } vorgang) return Task.CompletedTask;

        var parameter = new MudBlazor.DialogParameters<RueckfrageDialog>
        {
            { x => x.Frage, $"Rechnung {vorgang.Rechnungsnummer} ({Vorgangsdarstellung.Text(vorgang.Status)}) wird mit dem PDF gelöscht. {Neuanlage} Das kann nicht rückgängig gemacht werden." },
            { x => x.Tun, () => Api.RechnungLoeschen(vorgang.Id) },
            { x => x.ErfolgsMeldung, "Rechnung gelöscht." },
        };
        return DialogService.ZeigenUndNeuLaden("Rechnung löschen", parameter, Laden);
    }

    private Task Herunterladen(DateianhangDto a) => Dateidienst.Herunterladen(Api, Rueckmeldung, a);

    /// Der Entwurf wird VOR dem Oeffnen geladen - schlaegt das fehl, geht kein Dialog auf
    /// und die Servermeldung steht als Snackbar da (siehe den Kommentar an
    /// Bausteine/KundenpostDialog).
    /// Fuehrt auf die Kundenpost-Seite - seit dem 2026-09-15 gibt es keinen Dialog mehr.
    /// Den Entwurf laedt die Zielseite selbst; hier wird nur noch gesprungen.
    private void AnKundenSenden()
    {
        if (rechnung is not { } v) return;
        Navigation.NavigateTo($"/termine/{TerminId}/kundenpost/rechnung/{v.Id}");
    }
}
