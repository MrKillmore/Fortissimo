using Fortissimo.Shared.Terminarten;
using Fortissimo.Shared.Termine;
using Fortissimo.Web.Api;
using Fortissimo.Web.Bausteine;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;

namespace Fortissimo.Web.Seiten.Verwaltung;

public partial class TerminNeu
{
    [Inject] private Fortissimo.Web.Api.Api Api { get; set; } = null!;
    [Inject] private NavigationManager Navigation { get; set; } = null!;
    [Inject] private Rueckmeldung Rueckmeldung { get; set; } = null!;

    private List<TerminartDto> terminarten = [];
    private string bezeichnung = "";
    private DateTime? datum;
    private int? terminartId;
    private string? fehler;

    /// Getrennt von `fehler`: `Speichern()` setzt `fehler` als Erstes auf null - ein
    /// Ladefehler der Terminarten verschwaende damit beim ersten Absenden, obwohl die Liste
    /// weiterhin leer ist.
    private string? ladefehler;

    /// Nur AKTIVE Terminarten - eine abgeschaltete darf nicht neu vergeben werden.
    /// `Auswahleintrag.Aus` mit `aktuelleId: null`, weil es beim Anlegen keinen bereits
    /// zugeordneten Wert gibt, der ausnahmsweise dabeibleiben muesste.
    private IReadOnlyList<Auswahleintrag> Terminarten =>
        Auswahleintrag.Aus(terminarten, null, a => a.Id, a => a.Aktiv, a => a.Wert, a => a.Sortierung);

    /// `Pflichtfeld.Fehlt` arbeitet auf Zeichenketten; das Datum wird dafuer in eine
    /// uebersetzt. Null heisst leer heisst gesperrt.
    private string? DatumAlsText => datum is { } d ? Anzeige.Tagesdatum(d) : null;

    /// **Kein `Ladehelfer.Notfalls`**: Der Helfer ist nur fuer NEBENlisten gedacht, nie fuer
    /// ein Formular. Die Terminart steht nicht in `Pflichtfelder` (das nimmt Zeichenketten),
    /// der Knopf bliebe also offen, und nach dem Klick bekaeme der Benutzer "Bitte eine
    /// Terminart auswählen." zu einer Klappliste, die nichts enthaelt - eine Sackgasse, die
    /// wie ein Bedienfehler aussieht.
    ///
    /// `Fehlermeldung` statt eines `Ladezustand` um das dreifeldrige Formular: Datum und
    /// Bezeichnung lassen sich weiter ausfuellen, nur die Terminart fehlt - und die Meldung
    /// steht dort, wo die leere Klappliste steht.
    protected override async Task OnInitializedAsync() =>
        ladefehler = await Ladehelfer.Fehlermeldung(async () => terminarten = await Api.Terminarten());

    private async Task<bool> Speichern()
    {
        fehler = null;

        if (terminartId is not { } art)
        {
            fehler = "Bitte eine Terminart auswählen.";
            return false;
        }

        try
        {
            // WEDER Mindestbesetzung NOCH PreisCent setzen: Beide gehen dann als `null`
            // hinaus (JsonVertrag gibt Nullwerte aus), und `null` ist fuer den Server von
            // "fehlt" nicht zu unterscheiden - er uebernimmt beide von der Terminart
            // (TermineService.Create). Eine LEERE Liste hiesse dagegen "keine
            // Mindestbesetzung" und naehme dem Termin seine Vorgabe - ein Fehler, den kein
            // Test der Oberflaeche sehen wuerde, weil er serverseitig passiert.
            var neu = await Api.TerminAnlegen(new CreateTerminDto
            {
                Bezeichnung = bezeichnung,   // CreateTerminDto trimmt im Setter
                Datum = Kalendertag.AusEingabe(datum),
                TerminartId = art,
            });

            Rueckmeldung.Erfolg("Termin angelegt.");
            // Gleich weiter auf die Bearbeiten-Seite, wo Ort, Zeiten, Besetzung und Zusagen
            // stehen.
            Navigation.NavigateTo($"/termine/{neu.Id}/bearbeiten");
            return true;
        }
        catch (ApiFehler e)
        {
            fehler = e.Message;
            return false;
        }
        // Breiter gefangen als nur ApiFehler: Ein Verbindungsabbruch ist eine
        // HttpRequestException und liefe aus dem Submit-Handler in Blazors
        // Sammelbehandlung - es gibt kein ErrorBoundary im Projekt, der Benutzer saehe das
        // blazor-error-ui-Band ("Reload").
        catch (Exception)
        {
            fehler = "Das hat nicht geklappt. Bitte später noch einmal versuchen.";
            return false;
        }
    }
}
