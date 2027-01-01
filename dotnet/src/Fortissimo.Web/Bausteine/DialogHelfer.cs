using Fortissimo.Shared.Dateianhaenge;
using Fortissimo.Web.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Fortissimo.Web.Bausteine;

/// Die wiederkehrenden Dialog-Ablaeufe der Verwaltungsseiten an einer Stelle.
public static class DialogHelfer
{
    /// `neuLaden` laeuft nur, wenn der Dialog nicht abgebrochen wurde. Erweiterungsmethode
    /// auf `IDialogService`, damit der Aufruf am Rufort genauso liest wie
    /// `DialogService.ShowAsync(...)`.
    public static async Task ZeigenUndNeuLaden<TDialog>(this IDialogService dialogService, string titel,
        DialogParameters<TDialog> parameter, Func<Task> neuLaden)
        where TDialog : IComponent
    {
        var dialog = await dialogService.ShowAsync<TDialog>(titel, parameter);
        var ergebnis = await dialog.Result;
        if (ergebnis is { Canceled: false }) await neuLaden();
    }

    /// Oeffnet die Vorschau zu einem Dateianhang - auch damit die Entscheidung "was ist
    /// das fuer eine Datei" nicht an jeder Aufrufstelle einzeln faellt.
    ///
    /// KEIN Neuladen danach: Die Vorschau aendert nichts. Deshalb auch nicht ueber
    /// `ZeigenUndNeuLaden` mit einem leeren Rueckruf - das laese offen, ob das Neuladen
    /// vergessen wurde oder nicht noetig ist.
    public static Task ZeigeVorschau(this IDialogService dienst, DateianhangDto anhang)
    {
        var parameter = new DialogParameters<VorschauDialog>
        {
            { x => x.DateianhangId, anhang.Id },
            { x => x.Dateiname, anhang.Dateiname },
            { x => x.MimeTyp, anhang.MimeType },
            { x => x.Art, Dateiarten.Aus(anhang.Dateiname, anhang.MimeType) },
        };
        // MaxWidth.Large + FullWidth: Ein PDF in einem schmalen Dialog ist unlesbar. Auf
        // dem Telefon greift MudBlazors eigene Regel und der Dialog fuellt den Schirm.
        var optionen = new DialogOptions { MaxWidth = MaxWidth.Large, FullWidth = true };
        return dienst.ShowAsync<VorschauDialog>(anhang.Dateiname, parameter, optionen);
    }

    /// <summary>
    /// Zeigt ein soeben erzeugtes PDF - Listendruck, Stammblatt -, das nirgends abgelegt
    /// ist.
    ///
    /// **Vorschau statt sofortigem Herunterladen** (Wunsch des Nutzers vom 2026-09-16):
    /// Ein Klick auf „Drucken" legte bisher unmittelbar eine Datei im Download-Ordner ab.
    /// Wer nur nachsehen wollte, ob die richtigen Spalten drin sind, sammelte dort
    /// Dateien an. Jetzt erscheint das PDF erst im Fenster; der Knopf zum Behalten steht
    /// darin.
    /// </summary>
    /// <param name="ziel">
    /// Wohin das PDF abgelegt werden darf. Ohne Angabe fehlt der Knopf - siehe
    /// <see cref="Druckziel"/>.
    /// </param>
    /// <summary>
    /// Zeigt einen bereits geladenen Inhalt beliebiger Art - Noten als PDF, eine Aufnahme
    /// als Audio, ein Bild.
    ///
    /// **Warum nicht `ZeigeVorschau` mit der Id:** Jene Fassung lässt den Dialog selbst über
    /// `/dateianhaenge/{id}/download` nachladen, und dieser Endpunkt gehört der Verwaltung.
    /// Im Mitgliederbereich kommt der Inhalt über `/mein/noten/dateien/{id}` und liegt
    /// bereits vor, wenn dieser Dialog aufgeht.
    /// </summary>
    public static Task ZeigeInhaltVorschau(this IDialogService dienst, string dateiname, byte[] inhalt,
        string mimeTyp)
    {
        var parameter = new DialogParameters<VorschauDialog>
        {
            { x => x.Inhalt, inhalt },
            { x => x.Dateiname, dateiname },
            { x => x.MimeTyp, mimeTyp },
            { x => x.Art, Dateiarten.Aus(dateiname, mimeTyp) },
        };
        var optionen = new DialogOptions { MaxWidth = MaxWidth.Large, FullWidth = true };
        return dienst.ShowAsync<VorschauDialog>(dateiname, parameter, optionen);
    }

    public static Task ZeigePdfVorschau(this IDialogService dienst, string dateiname, byte[] inhalt,
        Druckziel? ziel = null)
    {
        var parameter = new DialogParameters<VorschauDialog>
        {
            { x => x.Inhalt, inhalt },
            { x => x.Dateiname, dateiname },
            { x => x.MimeTyp, "application/pdf" },
            { x => x.Art, Dateiart.Pdf },
            { x => x.Ziel, ziel },
        };
        var optionen = new DialogOptions { MaxWidth = MaxWidth.Large, FullWidth = true };
        return dienst.ShowAsync<VorschauDialog>(dateiname, parameter, optionen);
    }
}
