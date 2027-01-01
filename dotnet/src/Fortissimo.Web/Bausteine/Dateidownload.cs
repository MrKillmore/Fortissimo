using Fortissimo.Shared.Dateianhaenge;

namespace Fortissimo.Web.Bausteine;

/// "Inhalt holen, dem Browser anbieten, im Fehlerfall melden" an EINEM Ort - damit die
/// Fehlermeldung nicht an jeder Aufrufstelle auseinanderlaeuft.
///
/// Erweiterungsmethode und kein Mitglied von `Dateien`: Der Dienst kennt nur `IJSRuntime`.
/// Bekaeme er `Api` und `Rueckmeldung` in den Konstruktor, muesste jede Testklasse, die
/// heute nur `AddScoped&lt;Dateien&gt;()` registriert, auch eine `Api` stellen - eine
/// Abhaengigkeit, die `Speichere` gar nicht braucht.
public static class Dateidownload
{
    /// Laedt den Anhang und bietet ihn dem Browser zum Speichern an.
    public static Task Herunterladen(this Dateien dateien, Fortissimo.Web.Api.Api api,
        Rueckmeldung rueckmeldung, DateianhangDto anhang) =>
        dateien.Herunterladen(api, rueckmeldung, anhang.Id, anhang.Dateiname, anhang.MimeType);

    /// Dieselbe Sache aus Einzelteilen - fuer den `VorschauDialog`, der seine Datei ueber
    /// drei Parameter bekommt und kein DTO zur Hand hat.
    ///
    /// Breit gefangen, nicht nur `ApiFehler`: Ein Verbindungsabbruch ist eine
    /// `HttpRequestException` und ein Fehler im JavaScript eine `JSException`; beide liefen
    /// sonst aus einem Ereignishandler heraus, und ein `ErrorBoundary` gibt es nicht.
    public static async Task Herunterladen(this Dateien dateien, Fortissimo.Web.Api.Api api,
        Rueckmeldung rueckmeldung, int dateianhangId, string dateiname, string mimeTyp)
    {
        try
        {
            var inhalt = await api.DateianhangInhalt(dateianhangId);
            await dateien.Speichere(dateiname, inhalt, mimeTyp);
        }
        catch (Exception)
        {
            rueckmeldung.Fehler("Die Datei konnte nicht heruntergeladen werden.");
        }
    }
}
